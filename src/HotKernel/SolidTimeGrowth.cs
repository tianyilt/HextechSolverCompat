using CombatSolver;
using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static GrowthSourceHandle _solidTimeGrowth;

    private static void RegisterSolidTimeGrowth()
    {
        _solidTimeGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.SolidTime",
            () => ModelDb.Card<Apotheosis>(),
            card => !card.IsCanonical && card.Owner is { } owner
                && owner.GetRelic<SolidTimeRune>() is { IsMelted: false }
                && IsSolidTimeDeckPower(card, owner),
            _ => "Solid Time",
            context => GrowthOpportunityTarget.Bounded(context.MatchingCards.Count));
    }

    private static bool IsSolidTimeDeckPower(CardModel card, Player owner)
        => card.Type == CardType.Power && card.DeckVersion is { Type: CardType.Power } deckCard
            && deckCard.Owner == owner && deckCard.Pile?.Type == PileType.Deck
            && owner.Deck.Cards.Contains(deckCard);

    private static void DefineSolidTimeGrowth(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot)
    {
        if (_capture is not { } capture || capture.State.Players[0] is not { } owner
            || owner.GetRelic<SolidTimeRune>() is not { IsMelted: false } rune
            || owner.PlayerCombatState is not { } combat)
            return;

        var deckIndexes = new Dictionary<CardModel, int>(ReferenceEqualityComparer.Instance);
        foreach (CardModel deckCard in owner.Deck.Cards)
        {
            if (deckCard.Type == CardType.Power)
                deckIndexes.Add(deckCard, deckIndexes.Count + 1);
        }

        int cardIndex = 0;
        foreach (CardModel card in combat.AllCards)
        {
            ref HotCard hotCard = ref hot.Cards[cardIndex++];
            if (card.Type != CardType.Power || card.DeckVersion is not { } deckCard
                || !deckIndexes.TryGetValue(deckCard, out int deckIndex))
                continue;

            if (ctx.Cards[hotCard.CardDefId].PrivateKind != HotCardPrivateKind.None)
                throw Unsupported($"Solid Time requires a deck identity for {card.Id.Entry}");
            hotCard.CardPrivate = deckIndex;
        }

        int index = ctx.Relics.FindIndex(def => def.Entry == rune.Id.Entry);
        if (index < 0)
            throw Unsupported("Solid Time definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, rune.Id.Entry, HotHookMask.AfterCardPlayed, false);
        _capture = capture with { Effects = capture.Effects with { Powers = capture.Effects.Powers with
            { PlayerSolidTimeEntry = rune.Id.Entry } } };
    }

    private static void TrackSolidTimeGrowth(ref CombatHotState s, HotRules rules,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || (uint)args.CardIdx >= s.TotalCardCount
            || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].Type != CardType.Power || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerSolidTimeEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        ref readonly HotCard played = ref s.Cards[args.CardIdx];
        int deckIndex = played.CardPrivate;
        if (deckIndex <= 0 || (played.Flags & HotCardFlags.HasDeckVersion) == 0)
            return;

        // All combat copies of this deck card share a marker. Consume it once.
        for (int i = 0; i < s.TotalCardCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            if (card.CardPrivate == deckIndex && rules.Cards[card.CardDefId].Type == CardType.Power
                && rules.Cards[card.CardDefId].PrivateKind == HotCardPrivateKind.None)
                card.CardPrivate = 0;
        }
        s.Fool.Pad1++;
    }
}
