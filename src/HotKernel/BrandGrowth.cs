using CombatSolver;
using CombatSolver.HotKernel;
using CombatSolver.HotSearch;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const int BrandGrowthSlot = 11;
    private static GrowthSourceHandle _brandGrowth;

    private static void InstallBrandGrowth(Harmony harmony)
    {
        Patch(harmony, typeof(HotStatePacker), nameof(HotStatePacker.ZeroExplicitPadding),
            prefix: nameof(SaveBrandGrowth), postfix: nameof(RestoreBrandGrowth));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotEvaluator), "ComputeGrowthSummary"),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(AddBrandGrowthCredit)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplaceReadonlySpanIndexers)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotPlanMaterializer), nameof(HotPlanMaterializer.MaterializeFromSteps)),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReportBrandGrowth)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(MaterializeStrikeGrowth)));
        InstallStrikeGrowth();
        RegisterSacredTreasuresGrowth();
        RegisterWitchcapGrowth();
        RegisterIcathiasFallGrowth();
        RegisterSolidTimeGrowth();
        _brandGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.BrandUpgrade",
            () => ModelDb.Card<Brand>(),
            card => card is Brand && card.Owner?.Relics.Any(relic => relic is BrandUpgradeRune && !relic.IsMelted) == true,
            card => $"Upgrade: {card.Title}");
    }

    // CombatSolver treats its last growth slot as padding. Retain it in packed branches.
    private static void SaveBrandGrowth(ref CombatHotState s, out (ushort Brand, byte StrikeLow, byte StrikeHigh, byte Quest, ushort SolidTime) __state)
        => __state = (s.Growth[BrandGrowthSlot], s.PadCore1, s.PadCore2, s.PadCore3, s.Fool.Pad1);

    private static void RestoreBrandGrowth(ref CombatHotState s, (ushort Brand, byte StrikeLow, byte StrikeHigh, byte Quest, ushort SolidTime) __state)
    {
        s.Growth[BrandGrowthSlot] = __state.Brand;
        s.PadCore1 = __state.StrikeLow;
        s.PadCore2 = __state.StrikeHigh;
        s.PadCore3 = __state.Quest;
        s.Fool.Pad1 = __state.SolidTime;
    }

    private static void AddBrandGrowthCredit(in CombatHotState s, in HotSearchPolicy policy, ref int credit, ref int count)
    {
        if (policy.IgnoreLongTermRewards)
            return;

        int strikes = GetStrikeGrowth(in s);
        int storedPowers = s.Fool.Pad1;
        count += strikes + storedPowers;
        credit += policy.EffectiveGrowthBudgets.Get(_solidTimeGrowth) * storedPowers;
        if ((s.PadCore3 & SacredTreasuresGrowthBit) != 0)
        {
            count++;
            credit += policy.EffectiveGrowthBudgets.Get(_sacredTreasuresGrowth);
        }
        if ((s.PadCore3 & WitchcapGrowthBit) != 0)
        {
            count++;
            credit += policy.EffectiveGrowthBudgets.Get(_witchcapGrowth);
        }
        if ((s.PadCore3 & IcathiasFallGrowthBit) != 0)
        {
            count++;
            credit += policy.EffectiveGrowthBudgets.Get(_icathiasFallGrowth);
        }
        credit += policy.EffectiveGrowthBudgets.Get(_strikeGrowth) * strikes;

        int budget = policy.EffectiveGrowthBudgets.Get(_brandGrowth);
        if (budget > 0)
        {
            count += s.Growth[BrandGrowthSlot];
            credit += budget * s.Growth[BrandGrowthSlot];
        }
    }

    private static void ReportBrandGrowth(in HotSearchPolicy hotPolicy, SolverResult __result)
    {
        int budget = hotPolicy.EffectiveGrowthBudgets.Get(_brandGrowth);
        if (hotPolicy.IgnoreLongTermRewards || budget <= 0)
            return;

        SolverSnapshot snapshot = __result.Snapshot;
        int brandCredit = snapshot.GrowthHpCredit - hotPolicy.EffectiveGrowthBudgets.Credit(snapshot.GrowthRewards);
        if (brandCredit > 0)
            __result.Snapshot = snapshot with { GrowthRewards = snapshot.GrowthRewards.With(_brandGrowth, brandCredit / budget) };
    }
}
