using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private enum ForgeAction { Draw, Heal, Damage, Aim, Stretch, Orb, OrbSlot, Forging }

    private sealed record CombatForge(ForgeAction Action, int Amount, HotHookMask Hook);
    private sealed record KingForgers(Dictionary<string, CombatForge> Effects, int Energy, SingularityAIEffect Seed);

    private static KingForgers CaptureKingForgers(Player owner)
    {
        Dictionary<string, CombatForge> effects = new(StringComparer.Ordinal);
        int energy = 0;
        foreach (HextechForgeBase forge in owner.Relics.OfType<HextechForgeBase>())
        {
            if (forge.IsMelted || !forge.IsAvailableForPlayer(owner))
                continue;
            int stacks = Math.Max(1, forge.StackCount);
            if (forge is EnergyForge)
            {
                energy += stacks * forge.DynamicVars.Energy.IntValue;
                continue;
            }
            (ForgeAction action, string key, HotHookMask hook) = forge switch
            {
                DrawForge => (ForgeAction.Draw, "Cards", HotHookMask.ModifyHandDraw),
                RecoveryForge => (ForgeAction.Heal, "Heal", HotHookMask.AfterPlayerTurnStartEarly),
                HourglassForge => (ForgeAction.Damage, "Damage", HotHookMask.AfterPlayerTurnStartEarly),
                AimForge => (ForgeAction.Aim, "AimPower", HotHookMask.AfterSideTurnStart),
                StretchForge => (ForgeAction.Stretch, "StretchPower", HotHookMask.AfterSideTurnStart),
                SilverOrbForge => (ForgeAction.Orb, "OrbCount", HotHookMask.AfterSideTurnStart),
                OrbSlotForge => (ForgeAction.OrbSlot, "OrbSlots", HotHookMask.AfterSideTurnStart),
                ForgingForge => (ForgeAction.Forging, "ForgeAmount", HotHookMask.AfterSideTurnStart),
                _ => default,
            };
            if (hook == HotHookMask.None)
                continue;
            int amount = stacks * forge.DynamicVars[key].IntValue;
            if (!effects.TryAdd(forge.Id.Entry, new(action, amount, hook)))
                throw Unsupported($"Duplicate {forge.Id.Entry} forgers require merged stacks");
        }
        return new(effects, energy, CaptureSingularityAI(owner, 1));
    }

    private static void DefineKingForgers(HotRootBuilder.BuilderContext ctx, KingForgers forgers)
    {
        foreach (var (entry, forge) in forgers.Effects)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == entry);
            if (index < 0)
                throw Unsupported($"Forger definition {entry} could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry, forge.Hook, false);
            switch (forge.Action)
            {
                case ForgeAction.Aim:
                    ctx.EnsurePowerDefById(HotPowerId.AimPower);
                    break;
                case ForgeAction.Stretch:
                    ctx.EnsurePowerDefById(HotPowerId.StretchPower);
                    break;
                case ForgeAction.Forging:
                    ctx.EnsureCanonicalCardDef(ModelDb.Card<SovereignBlade>());
                    break;
                case ForgeAction.Orb:
                    ctx.EnsureOrbDef(ModelDb.Orb<LightningOrb>());
                    ctx.EnsureOrbDef(ModelDb.Orb<FrostOrb>());
                    ctx.EnsureOrbDef(ModelDb.Orb<DarkOrb>());
                    ctx.EnsureOrbDef(ModelDb.Orb<PlasmaOrb>());
                    ctx.EnsureOrbDef(ModelDb.Orb<GlassOrb>());
                    break;
            }
        }
    }

    private static void InstallEnergyForger(Harmony harmony)
        => Patch(harmony, typeof(HotRelics), nameof(HotRelics.HandleAfterEnergyResetLateRelics),
            postfix: nameof(ApplyEnergyForger));

    private static void ApplyEnergyForger(ref CombatHotState s, HotRules rules, HotExecScratch scratch)
    {
        if (!scratch.NeedsChoice && s.Player.CurrentHp > 0 && !HotCombatEngine.IsOverOrEnding(in s)
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.KingForgers is { Energy: > 0 } forgers)
            HotCombatEngine.GainEnergy(ref s, rules, forgers.Energy);
    }

    private static void ApplyKingForger(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.ModifyHandDraw or HotHookMask.AfterPlayerTurnStartEarly or HotHookMask.AfterSideTurnStart)
            || args.ActorSlot != 0 || scratch.NeedsChoice || s.Player.CurrentHp <= 0
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.KingForgers is not { } forgers
            || !forgers.Effects.TryGetValue(rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry, out CombatForge? forge)
            || forge.Hook != hook || (hook == HotHookMask.AfterSideTurnStart && args.Side != HotCombatSide.Player))
            return;

        switch (forge.Action)
        {
            case ForgeAction.Draw:
                args.HandDrawCount += forge.Amount;
                break;
            case ForgeAction.Heal:
                HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, 0, forge.Amount);
                break;
            case ForgeAction.Damage:
                Span<byte> enemies = stackalloc byte[HotLimits.MaxEnemies];
                int count = HotCombatEngine.SnapshotLivingEnemies(in s, enemies);
                for (int i = 0; i < count && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
                    HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0, (byte)(3 + enemies[i]), forge.Amount, false);
                break;
            case ForgeAction.Aim:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.AimPower, forge.Amount);
                break;
            case ForgeAction.Stretch:
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StretchPower, forge.Amount);
                break;
            case ForgeAction.OrbSlot when s.PlayerTurnNumber == 1:
                AddOrbSlotsWithOverflow(ref s, forge.Amount);
                break;
            case ForgeAction.Forging when s.PlayerTurnNumber == 1:
                HotCombatEngine.Forge(ref s, ref cold, rules, scratch, forge.Amount);
                break;
            case ForgeAction.Orb when s.PlayerTurnNumber == 1:
                for (int i = 0; i < forge.Amount && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
                {
                    int roll = HextechStableRandom.IndexFromRawParts(5, [.. forgers.Seed.HashPrefix,
                        "|silver-orb-forge|", forgers.Seed.PlayerKey, "|round|", s.RoundNumber.ToString(), "|ordinal|", i.ToString()]);
                    HotCombatEngine.ChannelOrb(ref s, ref cold, rules, scratch, (HotOrbId)((int)HotOrbId.Lightning + roll));
                }
                break;
        }
    }
}
