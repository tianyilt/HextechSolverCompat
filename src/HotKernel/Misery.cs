using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record MiseryEffect(string Entry, SingularityAIEffect Seed, int Strength, int Dexterity);

    private static void ApplyMisery(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterSideTurnStart || args.Side != HotCombatSide.Player || args.ActorSlot != 0
            || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.Misery is not { } misery
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != misery.Entry)
            return;

        Span<(uint CombatId, byte Slot)> targets = stackalloc (uint, byte)[HotLimits.MaxEnemies];
        int count = 0;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (HotCombatEngine.IsValidEnemyTarget(in s, slot))
                targets[count++] = (s.Enemies[slot].Vital.CombatId, (byte)(slot + 3));
        }
        if (count == 0)
            return;

        targets[..count].Sort();
        int pick = HextechStableRandom.IndexFromRawParts(count,
            [.. misery.Seed.HashPrefix, "|misery-target|", misery.Seed.PlayerKey, "|", s.RoundNumber.ToString()]);
        byte target = targets[pick].Slot;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, 0, HotPowerId.StrengthPower, misery.Strength);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, 0, HotPowerId.DexterityPower, misery.Dexterity);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StrengthPower, -misery.Strength);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.DexterityPower, -misery.Dexterity);
    }
}
