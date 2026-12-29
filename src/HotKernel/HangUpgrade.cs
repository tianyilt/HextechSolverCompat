using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool ApplyUpgradedCardPower(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte ownerSlot, byte applierSlot, HotPowerId powerId,
        bool isCardSource, ref int __result)
    {
        if (applierSlot != 0 || !isCardSource || powerId is not (HotPowerId.NoDrawPower or HotPowerId.HangPower)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return true;

        // Bullet Time is the hot kernel's only self-applied No Draw with a card source.
        if (powerId == HotPowerId.NoDrawPower)
        {
            if (ownerSlot != 0 || !effects.Powers.BulletTimeUpgrade)
                return true;
            __result = 0;
            return false;
        }

        if (effects.Powers.HangUpgradeDefId == 0)
            return true;

        ushort defId = effects.Powers.HangUpgradeDefId;
        int current = HotCombatEngine.GetPowerAmount(in s, ownerSlot, defId);
        __result = HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, ownerSlot, applierSlot,
            defId, HangUpgradeRune.NextIncrease(current), isCardSource);
        return false;
    }
}
