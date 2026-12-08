using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyEnemyTungstenRod(ref CombatHotState s, HotRules rules, byte targetSlot,
        bool preBlock, int phase, ref decimal __result)
    {
        // Pass one is AfterOsty. Native powers such as Slippery run before the
        // Hextech modifier, while Buffer runs in the subsequent late pass.
        if (!preBlock && phase == 1 && targetSlot >= 3 && __result > 0m
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.TungstenRodReduction > 0
            && HotCombatEngine.GetCreatureRef(ref s, targetSlot).CurrentHp > 0)
            __result = TungstenRodEnemyHex.ReduceHpLoss(__result, effects.Powers.TungstenRodReduction);
    }
}
