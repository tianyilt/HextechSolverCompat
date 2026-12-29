using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void DefineUniversalSpiral(HotRootBuilder.BuilderContext __instance, EnchantmentModel enchantment, byte __result)
    {
        if (_capture == null || enchantment is not UniversalSpiral spiral || spiral.DynamicVars["Times"].IntValue != 1)
            return;

        HotEnchantmentDef original = __instance.Enchantments[__result];
        __instance.Enchantments[__result] = new HotEnchantmentDef
        {
            DefId = original.DefId,
            Entry = original.Entry,
            EnchantmentId = HotEnchantmentId.Spiral,
            HasMomentumExtraDamage = false,
        };
    }

    private static bool IsSponsorEntropyEnchantment(AbstractModel model)
    {
        var type = model.GetType();
        return type.FullName is "HextechRunesSponsorPack.EntropyDecrease" or "HextechRunesSponsorPack.EntropyIncrease"
            && type.Assembly.GetName().Name == "HextechRunesSponsorPack";
    }

    private static bool CheckSponsorEntropyCompatibility(AbstractModel model)
    {
        ValidateSponsorPackBinary(model);
        return false;
    }
}
