using System.Reflection;
using System.Runtime.CompilerServices;
using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool IsNecrobinderContract(RelicModel relic) => IsAbyssalContract(relic, 4);

    private static bool IsAutomatonContract(RelicModel relic) => IsAbyssalContract(relic, 5);

    private static bool IsAbyssalContract(RelicModel relic, int contractKind)
    {
        var type = relic.GetType();
        return !relic.IsMelted && type.FullName == "HextechRunesSponsorPack.AbyssalContractRune"
            && type.Assembly.GetName().Name == "HextechRunesSponsorPack"
            && type.GetProperty("SavedContract")?.GetValue(relic) is int value && value == contractKind;
    }

    private static void DefineNecrobinderContract(HotRootBuilder.BuilderContext ctx, string entry)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == entry);
        if (index < 0)
            throw Unsupported("Necrobinder Abyssal Contract definition could not be captured");

        ctx.EnsurePowerDef(ModelDb.Power<WeakPower>());
        ctx.EnsurePowerDef(ModelDb.Power<VulnerablePower>());
        ctx.EnsurePowerDef(ModelDb.Power<FrailPower>());
        ctx.EnsurePowerDef(ModelDb.Power<DoomPower>());
        ctx.EnsurePowerDef(ModelDb.Power<PoisonPower>());
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry, HotHookMask.BeforeSideTurnStart, false);
    }

    private static bool IsSponsorOpeningOrRewardRelic(RelicModel relic)
    {
        if (IsAbyssalContract(relic, 1))
            return true;

        var type = relic.GetType();
        return type.Assembly.GetName().Name == "HextechRunesSponsorPack"
            && type.FullName is "HextechRunesSponsorPack.StarlightSparkleRune" or "HextechRunesSponsorPack.GoldStarRelic"
                or "HextechRunesSponsorPack.EnchantmentMasterRune" or "HextechRunesSponsorPack.EntropyForge"
                or "HextechRunesSponsorPack.BasicForge" or "HextechRunesSponsorPack.EnchantmentForge"
                or "HextechRunesSponsorPack.ArcaneForge" or "HextechRunesSponsorPack.DollysMirrorForge"
                or "HextechRunesSponsorPack.EvolutionForge" or "HextechRunesSponsorPack.MysticForge"
                or "HextechRunesSponsorPack.CosplayRune";
    }

    private static readonly ConditionalWeakTable<Assembly, object> ReviewedSponsorPackAssemblies = new();

    private static void ValidateSponsorPackBinary(AbstractModel model)
    {
        ReviewedSponsorPackAssemblies.GetValue(model.GetType().Assembly, assembly =>
        {
            Entry.WarnIfUnreviewed(assembly, "HextechRunes Sponsor Pack 0.10.5",
                "029C442807ABCE1A2D04A3FB2D2D6864F30943720C5AC4A39578B82DD0D04973");
            return new object();
        });
    }

    private static void ApplyNecrobinderContract(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.BeforeSideTurnStart || args.Side != HotCombatSide.Player
            || activeRelicIdx >= rules.ActiveRelics.Length || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.NecrobinderContractEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        Span<byte> targets = stackalloc byte[3 + HotLimits.MaxEnemies];
        int count = 0;
        for (byte slot = 0; slot < 3; slot++)
        {
            if (HotCombatEngine.IsCreatureSlotValid(in s, slot)
                && HotCombatEngine.GetCreatureRef(ref s, slot).CurrentHp > 0)
                targets[count++] = slot;
        }
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte index = s.ActiveEnemyRoster[i];
            if (HotCombatEngine.IsValidEnemyTarget(in s, index))
                targets[count++] = (byte)(3 + index);
        }

        for (int i = 0; i < count; i++)
        {
            for (int roll = 0; roll < 5; roll++)
            {
                HotPowerId debuff = HotRng.NextInt(ref s.Rng[(int)HotRngStream.Niche], 5) switch
                {
                    0 => HotPowerId.WeakPower,
                    1 => HotPowerId.VulnerablePower,
                    2 => HotPowerId.FrailPower,
                    3 => HotPowerId.DoomPower,
                    _ => HotPowerId.PoisonPower,
                };
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, targets[i], 0,
                    rules.GetPowerDefId(debuff), 1, isCardSource: false);
            }
        }
    }
}
