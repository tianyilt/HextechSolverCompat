using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record PlayerJeweledGauntletEffect(string Entry, string[] HashPrefix);

    private static readonly FieldInfo JeweledGauntletOrdinal =
        AccessTools.DeclaredField(typeof(JeweledGauntletRune), "_replayRollsThisCombat");

    private static PlayerJeweledGauntletEffect? CapturePlayerJeweledGauntlet(Player owner)
    {
        var rune = owner.Relics.OfType<JeweledGauntletRune>().FirstOrDefault(relic => !relic.IsMelted);
        if (rune == null)
            return null;

        var run = (RunState)owner.RunState;
        return new(rune.Id.Entry,
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString(),
                "|jeweled-gauntlet-replay|", HextechStableRandom.PlayerKey(owner)]);
    }

    private static void DefinePlayerJeweledGauntlet(HotRootBuilder.BuilderContext ctx, PlayerJeweledGauntletEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Jeweled Gauntlet definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry,
            HotHookMask.ModifyCardPlayCount | HotHookMask.BeforeCardPlayed, true);
    }

    private static void ApplyPlayerJeweledGauntlet(ref CombatHotState s, HotRules rules,
        HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.ModifyCardPlayCount or HotHookMask.BeforeCardPlayed)
            || args.ActorSlot != 0 || args.CardDefId == 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerJeweledGauntlet is not { } gauntlet)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != gauntlet.Entry)
            return;

        ref int ordinal = ref s.RelicStates[relic.StateSlot].Current;
        if (hook == HotHookMask.BeforeCardPlayed)
        {
            // The resolver checks play count before the first callback in each series.
            if (args.PlayIndex == 0)
                ordinal++;
            return;
        }

        string target = "none";
        if (HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot))
        {
            uint id = HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CombatId;
            target = id != uint.MaxValue ? id.ToString() : args.TargetSlot < 3 ? "Player" : "Enemy";
        }

        int roll = HextechStableRandom.IndexFromRawParts(100,
            [.. gauntlet.HashPrefix, "|", s.RoundNumber.ToString(), "|", ordinal.ToString(),
                "|", target, "|", rules.Cards[args.CardDefId].Entry]);
        if (roll < 33)
            args.PlayCount++;
    }
}
