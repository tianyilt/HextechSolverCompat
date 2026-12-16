using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record PlayerSingularityAIEffect(string Entry, SingularityAIEffect Seed, CardModel[] Pool,
        string PoolKey, ushort[]? Cards = null);

    private static PlayerSingularityAIEffect CapturePlayerSingularityAI(Player owner, SingularityAIRune rune)
    {
        CardModel[] pool = CardFactory.FilterForCombat(
                owner.Character.CardPool.GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.Type == CardType.Power && card.CanBeGeneratedByModifiers)
            .OrderBy(HextechStableRandom.CardKey, StringComparer.Ordinal).ToArray();
        if (pool.Any(card => card.GetType().Assembly != typeof(CardModel).Assembly))
            throw Unsupported("Singularity AI generation pool contains custom cards");

        return new(rune.Id.Entry, CaptureSingularityAI(owner, 1), pool, HextechStableRandom.CardPileKey(pool));
    }

    private static PlayerSingularityAIEffect DefinePlayerSingularityAI(HotRootBuilder.BuilderContext ctx,
        PlayerSingularityAIEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Singularity AI definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.BeforeHandDraw, false);
        return effect with { Cards = effect.Pool.Select(ctx.EnsureCanonicalCardDef).ToArray(), Pool = [] };
    }

    private static void ApplyPlayerSingularityAI(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerSingularityAI is not { Cards: { Length: > 0 } cards } effect
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != effect.Entry)
            return;

        int selected = HextechStableRandom.IndexFromRawParts(cards.Length,
            [.. effect.Seed.HashPrefix, "|singularity-ai-player-power|", effect.Seed.PlayerKey, "|",
                s.RoundNumber.ToString(), "|", s.HistoryCardsDrawn.ToString(), "|pool|", effect.PoolKey]);
        HotCard card = CreateFreshCombatCard(ref s, rules.Cards[cards[selected]], upgraded: false);
        HotPotions.SetCardFreeThisTurn(ref card, ref cold);
        HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in card, HotPileKind.Hand);
    }
}
