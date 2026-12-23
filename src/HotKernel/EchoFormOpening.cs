using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool HasOpeningSerpentFormUpgrade(Player player)
        => HextechPlayerContextHelper.IsSilentPlayer(player)
            && player.Relics.Any(relic => relic is SerpentFormUpgradeRune && !relic.IsMelted);

    private static bool HasOpeningMythicFormUpgrade(Player player)
        => HextechPlayerContextHelper.IsFoolPlayer(player)
            && player.GetRelic<MythicFormUpgradeRune>() is { IsMelted: false };

    private static bool RequiresNativeOpeningForms(Player player, PlayerCombatState combat)
    {
        bool echo = player.GetRelic<EchoFormUpgradeRune>() is { IsMelted: false };
        bool serpent = HasOpeningSerpentFormUpgrade(player);
        bool mythic = HasOpeningMythicFormUpgrade(player);
        return combat.AllCards.Where(card => card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard)
            .Where(card => (echo && card is EchoForm) || (serpent && card is SerpentForm) || (mythic && card is MythicForm))
            .Skip(1).Any();
    }

    private static void PlayOpeningForm(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotCustomCardId form)
    {
        int formIndex = -1;
        for (int i = 0; i < s.ExhaustStart; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].CardId != form)
                continue;
            if (formIndex >= 0)
                throw new HotCapacityExceededException($"Multiple opening {form} cards require native setup.");
            formIndex = i;
        }

        if (formIndex < 0)
            return;

        int playIndex = HotPiles.MoveCard(ref s, formIndex, HotPileKind.Play, s.PlayCount);
        HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, playIndex);
    }
}
