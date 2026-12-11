using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool IsEnemyDebuffReceived(in CombatHotState s, HotRules rules, in HotHookArgs args)
    {
        int enemySlot = args.TargetSlot - 3;
        if ((uint)enemySlot >= s.EnemyCount || s.Enemies[enemySlot].Vital.CurrentHp <= 0
            || args.Amount == 0 || args.PowerDefId == 0 || args.PowerDefId >= rules.Powers.Length
            || _canonicalPowers == null
            || !_canonicalPowers.TryGetValue(rules.Powers[args.PowerDefId].Entry, out PowerModel? power)
            || power is ITemporaryPower || power.GetTypeForAmount(args.Amount) != PowerType.Debuff)
            return false;

        // ApplyPowerRaw carries card-source presence in IsCardBlock for this hook.
        return args.Amount > 0 || (power.AllowNegative && power.GetTypeForAmount(-args.Amount) == PowerType.Buff
            && args.ActorSlot != args.TargetSlot && (args.ActorSlot != 0xFF || args.IsCardBlock));
    }
}
