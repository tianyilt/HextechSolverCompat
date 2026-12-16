using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static decimal EnemyPersistentMaxHpMultiplier(in CombatHotState s, CombatEffects effects)
    {
        PowerEffects powers = effects.Powers;
        decimal multiplier = effects.StatsMultiplier * powers.GoldenSpatulaMultiplier
            * powers.AstralHpMultiplier * powers.GoliathHpMultiplier * (powers.EntomancerHpMultiplier ?? 1m);
        if (powers.MindToMatter)
            multiplier *= PermanentDeckMultiplier(in s, powers);
        return multiplier;
    }

    private static decimal EnemyAnthonyBiasMultiplier(in CombatHotState s, PowerEffects powers)
        => powers.EnemyAnthonyBias ? PermanentDeckMultiplier(in s, powers) : 1m;

    private static decimal PermanentDeckMultiplier(in CombatHotState s, PowerEffects powers)
        => 1m + 0.01m * s.RelicStates[powers.PermanentDeckSlot].Current;

    private static void RemovePermanentDeckCard(ref CombatHotState s, HotRules rules)
    {
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PermanentDeckSlot >= 0)
        {
            ref int deckCount = ref s.RelicStates[effects.Powers.PermanentDeckSlot].Current;
            deckCount = Math.Max(0, deckCount - 1);
        }
    }
}
