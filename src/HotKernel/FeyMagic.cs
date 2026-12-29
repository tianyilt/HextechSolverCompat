using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyEnemyFeyMagic(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, in HotHookArgs args, int stateSlot)
    {
        ref HotRelicState pending = ref s.RelicStates[stateSlot];
        // The live turn callback filters CombatState.PlayerCreatures, so pet hits never apply the debuffs.
        if (hook == HotHookMask.AfterDamageGiven && args.TargetSlot == 0 && args.UnblockedDamage > 0
            && s.Player.CurrentHp > 0 && args.ActorSlot >= 3 && pending.Current == 0
            && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot))
        {
            pending = new HotRelicState
            {
                Current = 1,
                PreviousOrAux = unchecked((int)s.Enemies[args.ActorSlot - 3].Vital.CombatId),
            };
            return;
        }

        if (hook != HotHookMask.BeforeSideTurnStart || args.Side != HotCombatSide.Player || pending.Current == 0)
            return;

        uint sourceId = unchecked((uint)pending.PreviousOrAux);
        pending = default;
        if (s.Player.CurrentHp <= 0)
            return;

        byte source = byte.MaxValue;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (s.Enemies[slot].Vital.CombatId == sourceId)
            {
                source = (byte)(3 + slot);
                break;
            }
        }

        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, source, HotPowerId.ShrinkPower, 1);
        if (!scratch.NeedsChoice)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, source, HotPowerId.NoDrawPower, 1);
    }
}
