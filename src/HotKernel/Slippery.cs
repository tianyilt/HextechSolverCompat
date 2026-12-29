using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const HotPowerFlags SlipperyReducedHit = (HotPowerFlags)(1 << 5);

    private static bool ApplyHextechSlippery(ref CombatHotState s, HotRules rules,
        HotHookMask hook, int powerIdx, in HotHookArgs args)
    {
        ref HotPower power = ref s.Powers[powerIdx];
        if (args.TargetSlot != power.OwnerSlot || power.Amount <= 0)
            return false;

        if (hook == HotHookMask.ModifyDamageCap && !args.BoolFlag && args.Amount == 1 && args.DecimalValue > 1m
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && (effects.Enemy & EnemyEffects.TungstenRod) != 0 && power.OwnerSlot >= 3)
        {
            power.Flags |= SlipperyReducedHit;
        }
        else if (hook == HotHookMask.AfterDamageReceived && (power.Flags & SlipperyReducedHit) != 0)
        {
            // The native Hextech fix consumes one stack at AfterDamageReceived
            // when Tungsten Rod zeroed an HP loss that Slippery first capped.
            power.Flags &= ~SlipperyReducedHit;
            if (args.UnblockedDamage == 0)
            {
                HotCombatEngine.DecrementPowerAt(ref s, rules, powerIdx);
                return true;
            }
        }

        return false;
    }
}
