using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyEnemyChargeUp(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, in HotHookArgs args)
    {
        int enemySlot = args.TargetSlot - 3;
        if ((uint)enemySlot >= s.EnemyCount || s.Enemies[enemySlot].Vital.CurrentHp <= 0
            || args.Amount == 0 || args.PowerDefId == 0 || args.PowerDefId >= rules.Powers.Length
            || _canonicalPowers == null
            || !_canonicalPowers.TryGetValue(rules.Powers[args.PowerDefId].Entry, out PowerModel? power)
            || power is ITemporaryPower || power.GetTypeForAmount(args.Amount) != PowerType.Debuff)
            return;

        // ApplyPowerRaw preserves the card source flag for the existing Tormentor hook.
        if (args.Amount < 0 && (!power.AllowNegative || power.GetTypeForAmount(-args.Amount) != PowerType.Buff
            || args.ActorSlot == args.TargetSlot || (args.ActorSlot == 0xFF && !args.IsCardBlock)))
            return;

        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
            HotPowerId.VigorPower, 1);
    }
}
