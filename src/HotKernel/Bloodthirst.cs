using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyPlayerBloodthirst(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || args.TargetSlot < 3 || args.UnblockedDamage <= 0
            || (args.ActorSlot >= 3 && args.CardDefId == 0) || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerBloodthirstEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int heal = (int)decimal.Floor(args.UnblockedDamage * effects.Powers.PlayerBloodthirstFraction);
        if (heal > 0)
            HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, 0, heal);
    }

    private static void ApplyEnemyBloodthirst(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, in HotHookArgs args, decimal fraction)
    {
        if (args.TargetSlot != 0 || args.ActorSlot < 3 || args.UnblockedDamage <= 0
            || s.Player.CurrentHp <= 0 || !HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            || (s.Enemies[args.ActorSlot - 3].Vital.Flags & HotCreatureFlags.Alive) == 0)
            return;

        int heal = Math.Max(1, (int)decimal.Floor(args.UnblockedDamage * fraction));
        HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, args.ActorSlot, heal);
    }
}
