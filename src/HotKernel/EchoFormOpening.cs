using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool HasMultipleOpeningEchoForms(PlayerCombatState combat)
        => combat.AllCards.Where(card => card is EchoForm && card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard)
            .Skip(1).Any();

    private static void PlayOpeningEchoForm(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch)
    {
        int echoIndex = -1;
        for (int i = 0; i < s.ExhaustStart; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].CardId != HotCustomCardId.EchoForm)
                continue;
            if (echoIndex >= 0)
                throw new HotCapacityExceededException("Multiple opening Echo Forms require native setup.");
            echoIndex = i;
        }

        if (echoIndex < 0)
            return;

        int playIndex = HotPiles.MoveCard(ref s, echoIndex, HotPileKind.Play, s.PlayCount);
        HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, playIndex);
    }
}
