using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string SpinyToadEntryPrefix = "HEXTECH_COMPAT_SPINY_TOAD_";

    private static PowerEffects AddSpinyToadRules(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, RootCapture capture, PowerEffects powers)
    {
        ctx.EnsurePowerDef(ModelDb.Power<ThornsPower>());
        var tracking = capture.Modifier!.CombatTracking;
        int round = hot.RoundNumber;
        int lastRound = HextechCombatProcTracker.GetGlobalProcsInCombat(tracking,
            $"round-once:{MonsterHexKind.SpinyToad}:{round}") > 0 ? round : 0;
        int roundSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
            "HEXTECH_COMPAT_SPINY_TOAD_ROUND", HotHookMask.BeforeSideTurnStart | HotHookMask.BeforeTurnEnd, lastRound);
        int first = hot.RelicStateCount;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                SpinyToadEntryPrefix + "ENEMY_" + i, HotHookMask.None, 0);
            if (i >= hot.EnemyCount)
                continue;
            uint id = hot.Enemies[i].Vital.CombatId;
            hot.RelicStates[slot].PreviousOrAux = unchecked((int)id);
            hot.RelicStates[slot].Current = tracking.EnemySpinyToadTemporaryThorns.GetValueOrDefault(id);
        }

        return powers with { ToadRoundSlot = roundSlot, ToadEnemySlot = first };
    }

    private static void DispatchSpinyToad(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, HotCombatSide side, PowerEffects powers)
    {
        if (powers.ToadRoundSlot < 0)
            return;

        if ((hook == HotHookMask.BeforeTurnEnd && side == HotCombatSide.Player)
            || (hook == HotHookMask.BeforeSideTurnStart && side == HotCombatSide.Enemy))
        {
            Span<(uint Id, byte Slot)> pending = stackalloc (uint, byte)[HotLimits.MaxEnemies];
            int count = 0;
            for (byte i = 0; i < s.EnemyCount; i++)
            {
                HotRelicState record = s.RelicStates[powers.ToadEnemySlot + i];
                if (record.Current > 0)
                    pending[count++] = (unchecked((uint)record.PreviousOrAux), i);
            }
            pending[..count].Sort();
            foreach (var (id, i) in pending[..count])
            {
                ref HotRelicState record = ref s.RelicStates[powers.ToadEnemySlot + i];
                int thorns = record.Current;
                record.Current = 0;
                HotCreature enemy = s.Enemies[i].Vital;
                if (enemy.CombatId == id && enemy.CurrentHp > 0
                    && (enemy.Flags & HotCreatureFlags.ActiveInRoster) != 0)
                {
                    byte target = (byte)(3 + i);
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target,
                        HotPowerId.ThornsPower, -thorns);
                }
                if (scratch.NeedsChoice)
                    return;
            }
            return;
        }

        if (hook != HotHookMask.BeforeSideTurnStart || side != HotCombatSide.Player)
            return;

        ref int consumedRound = ref s.RelicStates[powers.ToadRoundSlot].Current;
        if (consumedRound == s.RoundNumber)
            return;
        consumedRound = 0;
        if (s.Player.CurrentHp <= 0 || !HextechRoundInterval.IsDue(s.RoundNumber, 2))
            return;

        consumedRound = s.RoundNumber;
        for (int r = 0; r < s.RosterCount && !scratch.NeedsChoice; r++)
        {
            byte i = s.ActiveEnemyRoster[r];
            if (s.Enemies[i].Vital.CurrentHp <= 0)
                continue;
            byte target = (byte)(3 + i);
            int before = HotCombatEngine.GetPowerAmountById(in s, rules, target, HotPowerId.ThornsPower);
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target,
                HotPowerId.ThornsPower, powers.ToadThorns);
            int gained = HotCombatEngine.GetPowerAmountById(in s, rules, target, HotPowerId.ThornsPower) - before;
            if (gained <= 0)
                continue;
            ref HotRelicState record = ref s.RelicStates[powers.ToadEnemySlot + i];
            int id = unchecked((int)s.Enemies[i].Vital.CombatId);
            if (record.PreviousOrAux != id)
                record = new HotRelicState { PreviousOrAux = id };
            record.Current += gained;
        }
    }
}
