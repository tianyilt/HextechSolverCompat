using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record SingularityAIEffect(int Count, string PlayerKey, string[] HashPrefix);

    private static SingularityAIEffect CaptureSingularityAI(Player owner, int count)
    {
        var run = (RunState)owner.RunState;
        return new(count, HextechStableRandom.PlayerKey(owner),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]);
    }

    private static void ApplySingularityAI(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, SingularityAIEffect effect)
    {
        // The opening insertions have already run before a live setup root is captured.
        // Extra turns reuse the round's status rolls and consume new shuffle rolls for placement.
        string round = s.RoundNumber.ToString();
        for (int i = 0; i < effect.Count && !scratch.NeedsChoice; i++)
        {
            int status = HextechStableRandom.IndexFromRawParts(EnemyStatusCards.Length,
                [.. effect.HashPrefix, "|singularity-ai-status|", effect.PlayerKey, "|", round, "|", i.ToString()]);
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch,
                rules.GetCardDefId(EnemyStatusCards[status]), HotPileKind.Draw, dstOffset: -2, createdByPlayer: false);
        }
    }
}
