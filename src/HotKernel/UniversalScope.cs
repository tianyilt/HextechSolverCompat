using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record UniversalScopeEffect(UniversalScopeRuneBase? Leader, string Entry, int Chance,
        string PlayerKey, string[] HashPrefix, int Slot = -1);

    private static readonly FieldInfo ScopeOrdinalField =
        AccessTools.DeclaredField(typeof(UniversalScopeRuneBase), "_refundRollsThisCombat");

    private static UniversalScopeEffect? CaptureUniversalScope(Player owner)
    {
        var scopes = owner.Relics.OfType<UniversalScopeRuneBase>().Where(scope => !scope.IsMelted).ToArray();
        if (scopes.Length == 0)
            return null;

        var run = (RunState)owner.RunState;
        return new(scopes[0], scopes[0].Id.Entry,
            Math.Clamp(scopes.Sum(scope => scope.DynamicVars["ChancePercent"].IntValue), 0, 100),
            HextechStableRandom.PlayerKey(owner),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]);
    }

    private static void InstallUniversalScope(Harmony harmony)
    {
        Type cleanup = typeof(UniversalScopeCleanup);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ResolveMovedCardInPlay"),
            prefix: new HarmonyMethod(cleanup, nameof(UniversalScopeCleanup.Begin)),
            postfix: new HarmonyMethod(cleanup, nameof(UniversalScopeCleanup.ExpireMovedCard)),
            finalizer: new HarmonyMethod(cleanup, nameof(UniversalScopeCleanup.Restore)));
    }

    private static void ApplyUniversalScope(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || args.ActorSlot != 0 || args.PlayIndex + 1 != args.PlayCount
            || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.UniversalScope is not { Slot: >= 0 } scope
            || rules.ActiveRelics[activeRelicIdx].StateSlot != scope.Slot
            || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length)
            return;

        HotCardDef def = rules.Cards[args.CardDefId];
        int cardIndex = HotCombatEngine.FindCardIndexByUidAnyPile(in s, args.CardUid);
        if (def.Type != CardType.Attack || cardIndex < 0
            || (s.Cards[cardIndex].LocalKeywordsMask & HotCardKeywordMask.Unplayable) != 0)
            return;

        int ordinal = s.RelicStates[scope.Slot].Current++;
        if (scope.Chance <= 0 || (scope.Chance < 100 && HextechStableRandom.IndexFromRawParts(100,
            [.. scope.HashPrefix, "|universal-scope-refund|", scope.PlayerKey, "|", s.RoundNumber.ToString(),
                "|", ordinal.ToString(), "|", def.Entry]) >= scope.Chance))
            return;

        if (!HotCombatEngine.IsCombatEnding(in s, rules) && cardIndex >= s.PlayStart && cardIndex < s.PlayStart + s.PlayCount)
        {
            HotCombatEngine.MoveCardToHandOrDiscard(ref s, cardIndex);
            UniversalScopeCleanup.MovedUid = args.CardUid;
        }

        if (!args.IsAutoPlay && args.EnergySpent > 0)
            HotCombatEngine.GainEnergy(ref s, rules, args.EnergySpent);
        if (args.StarsSpent > 0)
            HotCombatEngine.GainStars(ref s, ref cold, rules, scratch, args.StarsSpent);
    }

    private static class UniversalScopeCleanup
    {
        [ThreadStatic] internal static ushort MovedUid;

        internal static void Begin(out ushort __state)
        {
            __state = MovedUid;
            MovedUid = 0;
        }

        internal static void ExpireMovedCard(ref CombatHotState s, ref HotColdSidecar? cold, HotExecScratch scratch)
        {
            if (MovedUid == 0 || scratch.NeedsChoice)
                return;
            int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, MovedUid);
            if (index >= 0)
                HotCostModifiers.ExpireAfterPlay(ref s.Cards[index], ref cold);
        }

        internal static void Restore(ushort __state) => MovedUid = __state;
    }
}
