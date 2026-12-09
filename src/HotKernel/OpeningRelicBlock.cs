using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool KeepSeparateOpeningBlockGrants(HotRules rules, HotRelicId relicId)
        => relicId is not (HotRelicId.CaptainsWheel or HotRelicId.HornCleat)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out _);

    private static void GrantOpeningRelicBlock(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch)
    {
        HotRelicId relicId = s.PlayerTurnNumber switch
        {
            2 => HotRelicId.HornCleat,
            3 => HotRelicId.CaptainsWheel,
            _ => HotRelicId.None,
        };
        if (relicId == HotRelicId.None || !rules.HasRelic(relicId)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out _))
            return;

        // Each native AfterBlockCleared callback settles and rounds its own grant.
        int block = relicId == HotRelicId.HornCleat ? 14 : 18;
        foreach (HotActiveRelic relic in rules.ActiveRelics)
        {
            if (scratch.NeedsChoice)
                break;
            if (rules.Relics[relic.RelicDefId].RelicId == relicId)
                HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, 0, block,
                    isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
        }
    }
}
