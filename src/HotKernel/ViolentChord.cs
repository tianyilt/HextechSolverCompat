using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyViolentChordUpgrade(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || args.ActorSlot != 0 || args.CardDefId == 0
            || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ViolentChordEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int mask = rules.Cards[args.CardDefId].MelodyTagMask & args.GainedMelodyMask;
        for (int melody = 1; melody <= 2 && !scratch.NeedsChoice && s.Player.CurrentHp > 0; melody++)
        {
            if ((mask & (1 << melody)) == 0)
                continue;

            int amount = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.ViolentChordPower);
            if (amount <= 0)
                return;

            HotCombatEngine.DamageAllEnemies(ref s, ref cold, rules, scratch, 0, amount, isPoweredAttack: false);
        }
    }
}
