using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CombatSolver.HotKernel;
using CombatSolver.HotSearch;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Orbs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static readonly FieldInfo OrbCountField = AccessTools.Field(typeof(CombatHotState), nameof(CombatHotState.OrbCount));
    private static readonly FieldInfo OrbCapacityField = AccessTools.Field(typeof(CombatHotState), nameof(CombatHotState.OrbCapacity));
    private static readonly FieldInfo OrbArrayField = AccessTools.Field(typeof(CombatHotState), nameof(CombatHotState.Orbs));
    private static readonly MethodInfo LiveOrbsGetter = AccessTools.PropertyGetter(typeof(OrbQueue), nameof(OrbQueue.Orbs));
    private static readonly MethodInfo StockAddOrbSlots = AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.AddOrbSlots));
    private static readonly MethodInfo StockRemoveOrbSlots = AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.RemoveOrbSlots));

    private static void InstallOrbOverflow(Harmony harmony)
    {
        var patch = new HarmonyMethod(typeof(HotKernelBridge), nameof(RewriteOrbAccess));
        Type[] types = [typeof(HotRootBuilder), typeof(HotCombatEngine), typeof(HotRelics), typeof(HotPotions),
            typeof(HotFoolTarot), typeof(HotContinuationStamp), typeof(HotEvaluator), typeof(HotRolloutEvaluator)];
        foreach (Type type in types)
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.GetMethodBody() == null || method.ContainsGenericParameters)
                    continue;
                if (method.DeclaringType == typeof(HotRootBuilder) && method.Name != nameof(HotRootBuilder.BuildFromLive))
                    continue;
                if (method == StockAddOrbSlots || method == StockRemoveOrbSlots)
                    continue;
                if (PatchProcessor.GetOriginalInstructions(method).Any(IsOrbInstruction))
                    harmony.Patch(method, transpiler: patch);
            }
        }
    }

    private static bool IsOrbInstruction(CodeInstruction instruction)
        => Equals(instruction.operand, OrbCountField) || Equals(instruction.operand, OrbCapacityField)
            || Equals(instruction.operand, OrbArrayField) || instruction.Calls(LiveOrbsGetter)
            || instruction.Calls(StockAddOrbSlots) || instruction.Calls(StockRemoveOrbSlots);

    private static MethodInfo OrbBridgeMethod(string name)
        => AccessTools.DeclaredMethod(typeof(HotKernelBridge), name);

    private static void ReplaceOrbCall(CodeInstruction instruction, string name)
    {
        instruction.opcode = OpCodes.Call;
        instruction.operand = OrbBridgeMethod(name);
    }

    private static IEnumerable<CodeInstruction> RewriteOrbAccess(
        IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        List<CodeInstruction> code = instructions.ToList();
        var seals = new HashSet<int>();
        var channelLimits = new HashSet<int>();
        var orbSpanIndexes = new HashSet<int>();
        int stateArg = Array.FindIndex(original.GetParameters(), p => p.ParameterType == typeof(CombatHotState).MakeByRefType());
        if (!original.IsStatic && stateArg >= 0)
            stateArg++;
        bool root = original.DeclaringType == typeof(HotRootBuilder);
        bool channel = original.DeclaringType == typeof(HotCombatEngine) && original.Name == nameof(HotCombatEngine.ChannelOrb);
        int channelLimitChecks = 0;

        for (int i = 0; i < code.Count; i++)
        {
            CodeInstruction instruction = code[i];
            if (instruction.Calls(LiveOrbsGetter) && root)
            {
                ReplaceOrbCall(instruction, nameof(GetInlineLiveOrbs));
            }
            else if (instruction.Calls(StockAddOrbSlots))
            {
                ReplaceOrbCall(instruction, nameof(AddOrbSlotsWithOverflow));
            }
            else if (instruction.Calls(StockRemoveOrbSlots))
            {
                ReplaceOrbCall(instruction, nameof(RemoveOrbSlotsWithOverflow));
            }
            else if (!root && (Equals(instruction.operand, OrbCountField) || Equals(instruction.operand, OrbCapacityField)))
            {
                bool count = Equals(instruction.operand, OrbCountField);
                if (instruction.opcode == OpCodes.Ldfld)
                {
                    ReplaceOrbCall(instruction, count ? nameof(ReadOrbCount) : nameof(ReadOrbCapacity));
                    if (channel && count && code[i + 1].LoadsConstant(HotLimits.MaxOrbs))
                    {
                        channelLimits.Add(i + 1);
                        channelLimitChecks++;
                    }
                }
                else if (instruction.opcode == OpCodes.Stfld)
                {
                    if (i > 0 && code[i - 1].opcode == OpCodes.Conv_U1)
                        code[i - 1].opcode = OpCodes.Nop;
                    ReplaceOrbCall(instruction, count ? nameof(WriteOrbCount) : nameof(WriteOrbCapacity));
                }
                else if (channel && count && instruction.opcode == OpCodes.Ldflda)
                {
                    if (code[i + 1].opcode != OpCodes.Dup || code[i + 2].opcode != OpCodes.Ldind_U1
                        || code[i + 7].opcode != OpCodes.Conv_U1 || code[i + 8].opcode != OpCodes.Stind_I1
                        || !code[i + 9].IsLdloc())
                        throw new InvalidOperationException("Could not widen the channel orb increment.");
                    ReplaceOrbCall(instruction, nameof(IncrementOrbCount));
                    for (int part = i + 1; part <= i + 9; part++)
                        Nop(code[part]);
                }
                else
                {
                    throw new InvalidOperationException($"Unexpected orb field access in {original.Name}: {instruction.opcode}");
                }
            }
            else if (!root && Equals(instruction.operand, OrbArrayField))
            {
                if (instruction.opcode != OpCodes.Ldflda || !code[i + 1].LoadsConstant(HotLimits.MaxOrbs)
                    || code[i + 2].operand is not MethodInfo asSpan || !asSpan.Name.StartsWith("InlineArrayAs", StringComparison.Ordinal))
                    throw new InvalidOperationException($"Unexpected orb array access in {original.Name}.");
                int item = code.FindIndex(i + 5, next => next.operand is MethodInfo getter
                    && getter.Name == "get_Item" && getter.DeclaringType is { IsConstructedGenericType: true } span
                    && span.GetGenericArguments()[0] == typeof(HotOrb));
                if (item < 0 || !orbSpanIndexes.Add(item))
                    throw new InvalidOperationException($"Could not locate the orb indexer in {original.Name}.");

                // Preserve the state address and the index expression, skipping the temporary span.
                for (int skip = i; skip < i + 5; skip++)
                    Nop(code[skip]);
            }
            else if (orbSpanIndexes.Contains(i))
            {
                bool mutates = original.Name is "ChannelOrb" or "EvokeOrb" or "TriggerOrbPassive" or "SyncOrbsOnFocusChanged";
                int use = i + 1;
                while (code[use].opcode == OpCodes.Nop)
                    use++;
                bool reads = code[use].opcode == OpCodes.Ldfld || code[use].opcode == OpCodes.Ldobj
                    || code[use].opcode == OpCodes.Cpobj;
                if (!mutates || reads)
                {
                    ReplaceOrbCall(instruction, nameof(ReadMutableOrb));
                }
                else
                {
                    int store = code.FindIndex(use, next =>
                        (!channel && next.opcode == OpCodes.Stfld && next.operand is FieldInfo f && f.DeclaringType == typeof(HotOrb))
                        || (code[use].opcode == OpCodes.Ldflda && (next.opcode == OpCodes.Stind_I4 || next.opcode == OpCodes.Stind_I2))
                        || ((next.opcode == OpCodes.Stobj || next.opcode == OpCodes.Cpobj
                            || (!channel && next.opcode == OpCodes.Initobj)) && Equals(next.operand, typeof(HotOrb))));
                    if (store < 0 || stateArg < 0 || !seals.Add(store))
                        throw new InvalidOperationException($"Could not isolate an orb write in {original.Name} at instruction {i}: {code[use]}.");
                    ReplaceOrbCall(instruction, nameof(WriteOrb));
                }
            }
            else if (instruction.operand is MethodInfo spanIndexer && spanIndexer.Name == "get_Item"
                && spanIndexer.DeclaringType is { IsConstructedGenericType: true } spanType
                && spanType.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>))
            {
                instruction.operand = OrbBridgeMethod(nameof(ReadSpanItem)).MakeGenericMethod(spanType.GetGenericArguments());
            }
        }

        if (channel && original.GetParameters()[^1].ParameterType == typeof(byte) && channelLimitChecks != 1)
            throw new InvalidOperationException("Could not find the fixed orb limit in ChannelOrb.");

        for (int i = 0; i < code.Count; i++)
        {
            if (channelLimits.Contains(i))
            {
                code[i].opcode = OpCodes.Ldarg;
                code[i].operand = stateArg;
                yield return code[i];
                yield return new CodeInstruction(OpCodes.Call, OrbBridgeMethod(nameof(GetChannelStorageLimit)));
            }
            else
            {
                yield return code[i];
            }
            if (seals.Contains(i))
            {
                yield return new CodeInstruction(OpCodes.Ldarg, stateArg);
                yield return new CodeInstruction(OpCodes.Call, OrbBridgeMethod(nameof(SealOrbWrite)));
            }
        }
    }

    private static void Nop(CodeInstruction instruction)
    {
        instruction.opcode = OpCodes.Nop;
        instruction.operand = null;
    }

    private static ref T ReadSpanItem<T>(in ReadOnlySpan<T> span, int index)
        => ref Unsafe.AsRef(in span[index]);
}
