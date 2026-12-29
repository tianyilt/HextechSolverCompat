using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Combat;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool ShouldDeferSpinToWin(in CombatHotState s, HotRules rules)
        => s.CurrentSide == HotCombatSide.Player && s.Player.CurrentHp > 0
            && (PlayerTurnPhase)s.PlayerPhase is PlayerTurnPhase.Play or PlayerTurnPhase.AutoPostPlay or PlayerTurnPhase.End
            && HotCombatEngine.IsInProgress(in s)
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.EnemySpinToWin;

    private static bool DeferSpinToWinEnergy(ref CombatHotState s, HotRules rules, int amount)
    {
        if (amount <= 0 || !ShouldDeferSpinToWin(in s, rules) || HotCombatEngine.IsOverOrEnding(in s))
            return true;

        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.NoEnergyGainPower) == 0)
            HotCombatEngine.ApplyPower(ref s, rules, 0, 0xFF, rules.GetPowerDefId(HotPowerId.EnergyNextTurnPower), amount);
        return false;
    }

    private static bool DeferSpinToWinDraw(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int drawCount, bool fromHandDraw, ref ushort lastDrawnCardDefId, ref int __result)
    {
        if (fromHandDraw || drawCount <= 0 || scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s)
            || !ShouldDeferSpinToWin(in s, rules))
            return true;

        // Existing draw prevention gets the first chance to claim the request.
        HotHookArgs args = new() { ActorSlot = 0, BoolFlag = true };
        if ((s.ActiveHookMask & (ulong)HotHookMask.ShouldDraw) != 0)
            HotCombatEngine.DispatchHooks(ref s, ref cold, rules, scratch, HotHookMask.ShouldDraw, ref args);
        if (args.BoolFlag && !scratch.NeedsChoice)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF, HotPowerId.DrawCardsNextTurnPower, drawCount);

        lastDrawnCardDefId = 0;
        __result = 0;
        return false;
    }
}
