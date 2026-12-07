using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallDrawYourSword(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.EvokeOrb)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallSwordEvokeReplacement)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "TryResolvePowerPreHooksAndArtifact"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallSwordFocusConversion)));
    }

    private static IEnumerable<CodeInstruction> InstallSwordEvokeReplacement(IEnumerable<CodeInstruction> instructions)
    {
        var getOrbId = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "GetOrbId");
        List<CodeInstruction> code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(getOrbId));
        if (index < 0 || code.FindLastIndex(instruction => instruction.Calls(getOrbId)) != index)
            throw new InvalidOperationException("Could not locate the orb effect dispatch for Draw Your Sword.");

        // Preserve the orb queue, repeat count and after-evoke dispatch. Only replace the orb effect.
        code.InsertRange(index + 1,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ResolveSwordEvoke))),
        ]);
        return code;
    }

    private static HotOrbId ResolveSwordEvoke(HotOrbId orbId, ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch)
    {
        if (s.Player.CurrentHp <= 0 || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.SwordEvokeFocus is not int focus)
            return orbId;

        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.FocusPower, focus);
        return HotOrbId.None;
    }

    private static IEnumerable<CodeInstruction> InstallSwordFocusConversion(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        List<CodeInstruction> code = instructions.ToList();
        const int powerIdArg = 8;
        const int amountArg = 9;
        // The first use of the power ID classifies negative amounts before Artifact.
        // By this point the original pre-hooks have already produced the final received amount.
        int index = code.FindIndex(instruction => instruction.IsLdarg(powerIdArg));
        if (index < 0 || !code.Take(index).Any(instruction => instruction.opcode == OpCodes.Call
            && Equals(instruction.operand, AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchHooks)))))
            throw new InvalidOperationException("Could not locate Focus reception before Artifact for Draw Your Sword.");

        Label vanilla = generator.DefineLabel();
        var loadState = new CodeInstruction(OpCodes.Ldarg_0);
        loadState.labels.AddRange(code[index].labels);
        code[index].labels.Clear();
        code[index].labels.Add(vanilla);
        code.InsertRange(index,
        [
            loadState, new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Ldarg_S, (byte)5),
            new(OpCodes.Ldarg_S, (byte)powerIdArg), new(OpCodes.Ldarg_S, (byte)amountArg),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ConvertSwordFocus))),
            new(OpCodes.Brfalse, vanilla), new(OpCodes.Ldc_I4_0), new(OpCodes.Ret),
        ]);
        return code;
    }

    private static bool ConvertSwordFocus(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch? scratch, byte ownerSlot, byte applierSlot, HotPowerId powerId, int amount)
    {
        if (ownerSlot != 0 || powerId != HotPowerId.FocusPower || amount == 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.SwordConvertsFocus)
            return false;

        HotCombatEngine.ApplyPowerCore(ref s, ref cold, rules, scratch, 0, applierSlot,
            rules.GetPowerDefId(HotPowerId.StrengthPower), amount, isCardSource: false);
        HotCombatEngine.ApplyPowerCore(ref s, ref cold, rules, scratch, 0, applierSlot,
            rules.GetPowerDefId(HotPowerId.DexterityPower), amount, isCardSource: false);
        return true;
    }

    private static void EnsureSwordPowerDefs(HotRootBuilder.BuilderContext ctx)
    {
        ctx.EnsurePowerDef(ModelDb.Power<FocusPower>());
        ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        ctx.EnsurePowerDef(ModelDb.Power<DexterityPower>());
    }
}
