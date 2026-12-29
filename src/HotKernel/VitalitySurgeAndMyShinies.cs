using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static decimal EnemyVitalityMultiplier(ref CombatHotState s, byte slot, CombatEffects effects)
        => effects.Powers.EnemyVitalitySurge && HotCombatEngine.IsCreatureSlotValid(in s, slot)
            ? VitalitySurgeEnemyHex.ResolveMultiplier(HotCombatEngine.GetCreatureRef(ref s, slot).MaxHp)
            : 1m;

    private static void ApplyMyShiniesGold(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterDamageGiven || args.TargetSlot < 3 || args.UnblockedDamage <= 0
            || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].CardId != HotCustomCardId.MyShinies
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.MyShiniesEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        GrantHextechGold(ref s, ref cold, rules, scratch, args.UnblockedDamage, effects.Powers);
    }

    private static void GrantHextechGold(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, decimal amount, PowerEffects powers)
    {
        if (rules.HasRelic(HotRelicId.Ectoplasm))
            return;

        int gold = (int)(amount * powers.HextechGoldMultiplier);
        s.Gold += gold;
        s.LongTermResourceValue += gold;
        if (gold > 0 && powers.DragonFruitHp is { } bonuses)
            foreach (int hp in bonuses)
                HotCombatEngine.GainMaxHp(ref s, ref cold, rules, scratch, 0, hp);
    }
}
