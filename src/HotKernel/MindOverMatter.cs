using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record MindOverMatterEffect(string Entry, string PlayerKey, string[] HashPrefix,
        CardModel[] Pool, string PoolKey)
    {
        public ushort[] Cards { get; set; } = [];
        public int DrawHistorySlot { get; set; }
    }

    private static void DefinePlayerMindOverMatter(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, MindOverMatterEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Mind Over Matter definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.BeforeHandDraw | HotHookMask.AfterCardDrawn, false);
        effect.DrawHistorySlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
            "HEXTECH_COMPAT_MIND_DRAW_HISTORY", HotHookMask.None, hot.HistoryCardsDrawn);
        effect.Cards = effect.Pool.Select(ctx.EnsureCanonicalCardDef).ToArray();
    }

    private static void ApplyPlayerMindOverMatter(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeHandDraw or HotHookMask.AfterCardDrawn) || args.ActorSlot != 0 || s.Player.CurrentHp <= 0
            || scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s) || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerMindOverMatter is not { Cards.Length: > 0 } effect
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != effect.Entry)
            return;

        if (hook == HotHookMask.AfterCardDrawn)
        {
            s.RelicStates[effect.DrawHistorySlot].Current = s.HistoryCardsDrawn;
            return;
        }

        int selected = HextechStableRandom.IndexFromRawParts(effect.Cards.Length,
            [.. effect.HashPrefix, "|mind-over-matter|", effect.PlayerKey, "|", s.RoundNumber.ToString(),
                "|", s.HistoryCardsDrawn.ToString(), "|pool|", effect.PoolKey]);

        HotCard card = CreateFreshCombatCard(ref s, rules.Cards[effect.Cards[selected]], upgraded: false);
        HotCombatEngine.ApplyCardKeywordOutsideUpgrade(ref card, HotCardKeywordMask.Ethereal);
        HotCombatEngine.CostSetThisCombat(ref card, ref cold, 0);
        HotCostModifiers.AddTempStarCost(ref card, ref cold, 0, clearsWhenTurnEnds: false, clearsWhenCardIsPlayed: false);
        HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in card, HotPileKind.Hand);
    }
}
