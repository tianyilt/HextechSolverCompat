using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static byte? _vampireResultPile;

    private static void InstallVampireCrawler(Harmony harmony)
    {
        var scope = typeof(VampirePlayScope);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ResolveMovedCardInPlay"),
            prefix: new HarmonyMethod(scope, nameof(VampirePlayScope.Begin)),
            finalizer: new HarmonyMethod(scope, nameof(VampirePlayScope.End)));
    }

    private static void ApplyVampireCrawler(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (_vampireResultPile != byte.MaxValue || args.ActorSlot != 0 || args.PlayIndex + 1 != args.PlayCount
            || args.CardDefId == 0 || rules.Cards[args.CardDefId].Type != CardType.Power
            || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.VampireCrawlerEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, args.CardUid);
        if (index >= 0 && (s.Cards[index].Flags & HotCardFlags.IsDupe) == 0)
            HotCombatEngine.ClonePlayedCardToDiscard(ref s, ref cold, rules, scratch, index);
    }

    private static class VampirePlayScope
    {
        internal static void Begin(out byte? __state)
        {
            __state = _vampireResultPile;
            _vampireResultPile = null;
        }

        internal static void End(byte? __state) => _vampireResultPile = __state;
    }
}
