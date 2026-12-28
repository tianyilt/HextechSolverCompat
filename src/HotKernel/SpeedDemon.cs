using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static readonly AccessTools.FieldRef<SpeedDemonRune, bool> PlayerSpeedDemonTriggered =
        AccessTools.FieldRefAccess<SpeedDemonRune, bool>("_triggeredThisTurn");

    private static void ApplyPlayerSpeedDemon(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.AfterDamageGiven)
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerSpeedDemonEntry is not { } entry)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != entry)
            return;

        ref int triggered = ref s.RelicStates[relic.StateSlot].Current;
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side == HotCombatSide.Player)
                triggered = 0;
            return;
        }

        if (triggered != 0 || scratch.NeedsChoice || args.TargetSlot < 3 || args.UnblockedDamage <= 0
            || (args.ActorSlot >= 3 && args.CardDefId == 0))
            return;

        triggered = 1;
        HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, 2, fromHandDraw: false);
    }
}
