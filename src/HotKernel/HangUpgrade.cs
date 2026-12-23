using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool ApplyUpgradedHangPower(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte ownerSlot, byte applierSlot, HotPowerId powerId,
        bool isCardSource, ref int __result)
    {
        // The Workshop solver applies HangPower only from Hang's card effect.
        if (powerId != HotPowerId.HangPower || applierSlot != 0 || !isCardSource
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.HangUpgradeDefId == 0)
            return true;

        ushort defId = effects.Powers.HangUpgradeDefId;
        int current = HotCombatEngine.GetPowerAmount(in s, ownerSlot, defId);
        __result = HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, ownerSlot, applierSlot,
            defId, HangUpgradeRune.NextIncrease(current), isCardSource);
        return false;
    }
}
