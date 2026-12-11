using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static decimal EnemyPersistentMaxHpMultiplier(in CombatHotState s, CombatEffects effects)
    {
        PowerEffects powers = effects.Powers;
        decimal multiplier = effects.StatsMultiplier * powers.GoldenSpatulaMultiplier
            * powers.AstralHpMultiplier * powers.GoliathHpMultiplier * (powers.EntomancerHpMultiplier ?? 1m);
        if (powers.MindToMatterSlot >= 0)
            multiplier *= 1m + 0.01m * s.RelicStates[powers.MindToMatterSlot].Current;
        return multiplier;
    }

    private static void RemoveMindToMatterDeckCard(ref CombatHotState s, HotRules rules)
    {
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.MindToMatterSlot >= 0)
        {
            ref int deckCount = ref s.RelicStates[effects.Powers.MindToMatterSlot].Current;
            deckCount = Math.Max(0, deckCount - 1);
        }
    }
}
