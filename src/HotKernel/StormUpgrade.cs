using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static int _stormLightning;

    private static void InstallStormUpgrade(Harmony harmony)
    {
        var bridge = typeof(HotKernelBridge);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ResolveMovedCardInPlay"),
            prefix: new HarmonyMethod(typeof(StormPlayScope), nameof(StormPlayScope.Begin)),
            transpiler: new HarmonyMethod(bridge, nameof(InsertLateStormCallback)),
            finalizer: new HarmonyMethod(typeof(StormPlayScope), nameof(StormPlayScope.End)));
    }

    private static IEnumerable<CodeInstruction> InsertLateStormCallback(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var enchantment = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ExecuteEnchantmentAfterPlay");
        var callback = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ChannelStormLightning));
        var code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(enchantment));
        if (index < 0 || index + 1 >= code.Count)
            throw new InvalidOperationException("Could not locate the end of card-play callbacks for Upgrade: Storm.");

        // The join is also used when there was no card left to dispatch an enchantment.
        Label continuePlay = generator.DefineLabel();
        CodeInstruction next = code[index + 1];
        CodeInstruction first = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(next);
        next.labels.Add(continuePlay);
        code.InsertRange(index + 1,
        [
            first,
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Call, callback),
            new CodeInstruction(OpCodes.Brfalse, continuePlay),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Ret),
        ]);
        return code;
    }

    private static bool ChannelStormLightning(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch)
    {
        int lightning = _stormLightning;
        _stormLightning = 0;
        for (int i = 0; i < lightning && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
            HotCombatEngine.ChannelOrb(ref s, ref cold, rules, scratch, HotOrbId.Lightning);
        return scratch.NeedsChoice;
    }

    private static class StormPlayScope
    {
        internal static void Begin(out int __state)
        {
            __state = _stormLightning;
            _stormLightning = 0;
        }

        internal static void End(int __state) => _stormLightning = __state;
    }
}
