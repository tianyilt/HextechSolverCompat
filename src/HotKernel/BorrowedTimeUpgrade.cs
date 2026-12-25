using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyBorrowedTimeUpgrade(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeCardPlayed or HotHookMask.AfterCardPlayed)
            || args.ActorSlot != 0 || args.CardDefId == 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || rules.Cards[args.CardDefId].CardId != HotCustomCardId.BorrowedTime
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.BorrowedTimeSlot < 0
            || rules.ActiveRelics[activeRelicIdx].StateSlot != effects.Powers.BorrowedTimeSlot)
            return;

        ref HotRelicState pending = ref s.RelicStates[effects.Powers.BorrowedTimeSlot];
        int amount = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.BorrowedTimePower);
        if (hook == HotHookMask.BeforeCardPlayed)
        {
            pending = new HotRelicState { Current = amount, PreviousOrAux = args.CardUid };
            return;
        }

        if (pending.PreviousOrAux != args.CardUid)
            return;
        int increase = amount - pending.Current;
        pending = default;
        if (increase > 0)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.BorrowedTimePower, -increase, isCardSource: true);
    }
}
