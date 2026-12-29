using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static int CountDeathWarrantDebuffs(in CombatHotState s, HotRules rules, byte dealerSlot)
    {
        Span<ushort> types = stackalloc ushort[HotLimits.MaxPowers];
        int count = 0;
        for (int i = 0; i < s.PowerCount; i++)
        {
            ref readonly HotPower power = ref s.Powers[i];
            if (power.OwnerSlot != dealerSlot || power.Amount == 0 || power.PowerDefId >= rules.Powers.Length)
                continue;

            HotPowerDef def = rules.Powers[power.PowerDefId];
            PowerType type = _canonicalPowers != null && _canonicalPowers.TryGetValue(def.Entry, out var model)
                ? model.GetTypeForAmount(power.Amount)
                : def.Type;
            if (type != PowerType.Debuff)
                continue;

            bool seen = false;
            foreach (ushort prior in types[..count])
            {
                if (prior != power.PowerDefId && rules.Powers[prior].Entry != def.Entry)
                    continue;
                seen = true;
                break;
            }
            if (!seen)
                types[count++] = power.PowerDefId;
        }

        return count;
    }
}
