using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record GiantSerpentsFangEffect(string Entry, decimal BlockFraction);

    private static void ApplyGiantSerpentsFang(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || args.TargetSlot < 3 || args.Amount <= 0
            || (args.ActorSlot >= 3 && args.CardDefId == 0) || activeRelicIdx >= rules.ActiveRelics.Length
            || !HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot) || HotCombatEngine.IsOverOrEnding(in s)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.GiantSerpentsFang is not { } fang
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != fang.Entry)
            return;

        ref HotCreature target = ref HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot);
        if (target.CurrentHp <= 0 || target.Block <= 0)
            return;

        int loss = (int)Math.Clamp(decimal.Ceiling(target.Block * fang.BlockFraction), 1, target.Block);
        target.Block -= loss;
        if (target.Block == 0 && (s.ActiveHookMask & (ulong)HotHookMask.AfterBlockBroken) != 0)
        {
            HotHookArgs broken = new() { ActorSlot = 0, TargetSlot = args.TargetSlot };
            HotCombatEngine.DispatchHooks(ref s, ref cold, rules, scratch, HotHookMask.AfterBlockBroken, ref broken);
        }
    }
}
