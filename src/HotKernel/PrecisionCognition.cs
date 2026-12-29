using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record SummonForgeEffect(string Entry, int Amount);

    private static void InstallPrecisionCognition(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchPlayerTurnStartHooks)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(IncludePrecisionCognitionInTurnStart)));
    }

    private static IEnumerable<CodeInstruction> IncludePrecisionCognitionInTurnStart(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var lookup = AccessTools.DeclaredMethod(typeof(HotRelicCatalog), nameof(HotRelicCatalog.FindByEntry));
        var eligible = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "IsAfterPlayerTurnStartRelic");
        List<CodeInstruction> code = instructions.ToList();
        int lookupIndex = code.FindIndex(instruction => instruction.Calls(lookup));
        int eligibilityIndex = code.FindIndex(instruction => instruction.Calls(eligible));
        if (lookupIndex < 0 || eligibilityIndex <= lookupIndex
            || code.FindLastIndex(instruction => instruction.Calls(eligible)) != eligibilityIndex)
            throw new InvalidOperationException("Could not locate normal player turn-start relic dispatch for Precision Cognition.");

        LocalBuilder entry = generator.DeclareLocal(typeof(string));
        code.InsertRange(eligibilityIndex + 1,
        [
            new(OpCodes.Ldloc, entry), new(OpCodes.Ldarg_2),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(IsPrecisionTurnStartRelic))),
        ]);
        var copy = new CodeInstruction(OpCodes.Dup);
        copy.labels.AddRange(code[lookupIndex].labels);
        code[lookupIndex].labels.Clear();
        code.InsertRange(lookupIndex, [copy, new(OpCodes.Stloc, entry)]);
        // Clear the entry when the next relic already has a vanilla ID.
        int relicIdRead = code.FindLastIndex(lookupIndex, instruction =>
            instruction.Calls(AccessTools.PropertyGetter(typeof(HotRelicDef), nameof(HotRelicDef.RelicId))));
        if (relicIdRead < 0)
            throw new InvalidOperationException("Could not locate the relic ID lookup for Precision Cognition.");
        // The definition is already on the IL stack. Clear the local without disturbing it.
        var clear = new CodeInstruction(OpCodes.Ldnull);
        clear.labels.AddRange(code[relicIdRead].labels);
        code[relicIdRead].labels.Clear();
        code.InsertRange(relicIdRead, [clear, new(OpCodes.Stloc, entry)]);
        return code;
    }

    private static bool IsPrecisionTurnStartRelic(bool eligible, string? entry, HotRules rules)
        => eligible || (entry != null && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && (effects.Powers.PrecisionEntry == entry || effects.Powers.UnbrokenSong?.Entry == entry
                || effects.Powers.ImmortalBoneEntry == entry || effects.Powers.SummonForge?.Entry == entry || effects.Powers.NecrobinderForge?.Entry == entry || effects.Powers.HappyAccident?.Entry == entry || effects.Powers.BlankCheck?.Entry == entry || effects.Powers.Misery?.Entry == entry
                || effects.Powers.RoyaltiesUpgradeEntry == entry));
}
