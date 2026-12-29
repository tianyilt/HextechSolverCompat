using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record CircleOfDeathEffect(string Entry, string[] HashPrefix, string PlayerKey);

    private static void DispatchCircleOfDeath(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.TargetSlot != 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || !HotCombatEngine.IsInProgress(in s) || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.CircleOfDeath is not { } circle)
            return;

        int damage = hook == HotHookMask.AfterBlockGained ? args.BlockGained : args.HealAmount;
        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (damage <= 0 || rules.Relics[relic.RelicDefId].Entry != circle.Entry)
            return;

        Span<byte> candidates = stackalloc byte[HotLimits.MaxEnemies];
        int count = 0;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte enemy = s.ActiveEnemyRoster[i];
            if (HotCombatEngine.IsValidEnemyTarget(in s, enemy) && s.Enemies[enemy].DeathPhase == HotDeathPhase.None)
                candidates[count++] = enemy;
        }
        if (count == 0)
            return;

        int ordinal = s.RelicStates[relic.StateSlot].Current++;
        int pick = HextechStableRandom.IndexFromRawParts(count,
            [.. circle.HashPrefix, "|circle-of-death-target|", circle.PlayerKey, "|", s.RoundNumber.ToString(),
                "|", damage.ToString(), "|", ordinal.ToString()]);
        HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0, (byte)(3 + candidates[pick]), damage,
            isPoweredAttack: false, isUnblockable: false);
    }
}
