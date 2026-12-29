using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static bool _summoningFromOminousPact;

    private static void ApplyOminousPact(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterPowerAmountChanged || args.ActorSlot != 0 || args.TargetSlot < 3
            || args.Amount <= 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || _summoningFromOminousPact
            || args.PowerDefId >= rules.Powers.Length || rules.Powers[args.PowerDefId].PowerId != HotPowerId.DoomPower
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.OminousPactEntry is not { } pact
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != pact)
            return;

        _summoningFromOminousPact = true;
        try
        {
            HotRegentNecro.SummonOsty(ref s, ref cold, rules, scratch, args.Amount);
        }
        finally
        {
            _summoningFromOminousPact = false;
        }
    }
}
