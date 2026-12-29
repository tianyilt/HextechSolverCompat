using System.Reflection;
using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallMiseryCardSource(Harmony harmony)
        => harmony.Patch(AccessTools.DeclaredMethod(typeof(HotRegentNecro), "TryExecuteCustomCardBody"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(IncludeMiseryCardSource)));

    private static IEnumerable<CodeInstruction> IncludeMiseryCardSource(IEnumerable<CodeInstruction> instructions)
    {
        var snapshot = AccessTools.DeclaredMethod(typeof(HotRegentNecro), "SnapshotTargetDebuffs");
        var apply = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.ApplyPower) && method.GetParameters().Length == 9);
        var spanRead = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReadSpanItem));
        var code = instructions.ToList();
        int start = code.FindIndex(instruction => instruction.Calls(snapshot));
        int copy = start < 0 ? -1 : code.FindIndex(start + 1, instruction => instruction.Calls(apply));
        if (copy < 1 || code[copy - 1].opcode != OpCodes.Ldc_I4_0)
            throw new InvalidOperationException("Could not locate Misery's debuff-copy application.");

        // Native Misery passes itself as card source even when keeping the original applier.
        code[copy - 1].opcode = OpCodes.Ldc_I4_1;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.operand is MethodInfo getter && getter.Name == "get_Item"
                && getter.DeclaringType is { IsConstructedGenericType: true } span
                && span.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>))
                instruction.operand = spanRead.MakeGenericMethod(span.GetGenericArguments());
        }
        return code;
    }
}
