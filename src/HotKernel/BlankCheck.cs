using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record BlankCheckEffect(string Entry, SingularityAIEffect Seed, CardModel[] Pool,
        string PoolKey, HashSet<string> EligibleCards, ushort[]? Cards = null);

    private static BlankCheckEffect CaptureBlankCheck(Player owner, BlankCheckRune rune)
    {
        CardModel[] pool = CardFactory.FilterForCombat(ModelDb.CardPool<ColorlessCardPool>()
                .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(HextechStableRandom.CardKey, StringComparer.Ordinal).ToArray();
        if (pool.Any(card => card.GetType().Assembly != typeof(CardModel).Assembly))
            throw Unsupported("Blank Check generation pool contains custom cards");

        return new(rune.Id.Entry, CaptureSingularityAI(owner, 1), pool, HextechStableRandom.CardPileKey(pool),
            ModelDb.AllCards.Where(HextechColorlessCardHelper.IsColorlessCard)
                .Select(card => card.Id.Entry).ToHashSet(StringComparer.Ordinal));
    }

    private static BlankCheckEffect DefineBlankCheck(HotRootBuilder.BuilderContext ctx, BlankCheckEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Blank Check definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry,
            HotHookMask.ModifyCardPlayResultLocation, false);
        return effect with { Cards = effect.Pool.Select(ctx.EnsureCanonicalCardDef).ToArray(), Pool = [] };
    }

    private static bool IsBlankCheckCard(HotRules rules, ushort cardDefId, BlankCheckEffect? effect)
        => effect != null && effect.EligibleCards.Contains(rules.Cards[cardDefId].Entry);

    private static void ApplyBlankCheck(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.AfterSideTurnStart or HotHookMask.ModifyCardPlayResultLocation)
            || args.ActorSlot != 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.BlankCheck is not { } effect
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != effect.Entry)
            return;

        if (hook == HotHookMask.ModifyCardPlayResultLocation)
        {
            if (args.CardDefId != 0 && args.ResultPile == (byte)HotPileKind.Discard
                && IsBlankCheckCard(rules, args.CardDefId, effect))
                args.ResultPile = (byte)HotPileKind.Exhaust;
            return;
        }

        if (args.Side != HotCombatSide.Player || scratch.NeedsChoice || s.Player.CurrentHp <= 0
            || effect.Cards is not { Length: > 0 } cards)
            return;

        int selected = HextechStableRandom.IndexFromRawParts(cards.Length,
            [.. effect.Seed.HashPrefix, "|blank-check-colorless-card|", effect.Seed.PlayerKey, "|",
                s.RoundNumber.ToString(), "|", s.HandCount.ToString(), "|", effect.PoolKey, "|pool|", effect.PoolKey]);
        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, cards[selected], HotPileKind.Hand);
    }
}
