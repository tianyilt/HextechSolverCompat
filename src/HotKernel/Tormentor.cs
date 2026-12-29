using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static bool _resolvingTormentor;

    private static void InstallTormentor(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ApplyPowerRaw"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(KeepTormentorPowerSource)));
    }

    private static IEnumerable<CodeInstruction> KeepTormentorPowerSource(IEnumerable<CodeInstruction> instructions)
    {
        var dispatch = AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchHooks));
        var source = AccessTools.Field(typeof(HotHookArgs), nameof(HotHookArgs.IsCardBlock));
        List<CodeInstruction> code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(dispatch));
        if (index < 0 || code.FindLastIndex(instruction => instruction.Calls(dispatch)) != index)
            throw new InvalidOperationException("Could not locate the power amount change dispatch for Tormentor.");

        // The solver already uses IsCardBlock to carry isCardSource in power pre-hooks.
        var duplicateArgs = new CodeInstruction(OpCodes.Dup);
        duplicateArgs.labels.AddRange(code[index].labels);
        code[index].labels.Clear();
        code.InsertRange(index,
        [
            duplicateArgs, new(OpCodes.Ldarg_S, (byte)8), new(OpCodes.Stfld, source),
        ]);
        return code;
    }

    private static void ApplyTormentor(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, in HotHookArgs args, PowerEffects powers)
    {
        int enemySlot = args.TargetSlot - 3;
        if (_resolvingTormentor || powers.BurnDefId == 0 || (uint)enemySlot >= s.EnemyCount
            || s.Enemies[enemySlot].Vital.CurrentHp <= 0 || args.PowerDefId == 0
            || args.PowerDefId >= rules.Powers.Length)
            return;

        HotPowerDef def = rules.Powers[args.PowerDefId];
        if (HotCombatEngine.TryGetTemporaryStatInfo(def.PowerId, out _, out _))
            return;
        bool debuff = args.Amount > 0 && def.Type == MegaCrit.Sts2.Core.Entities.Powers.PowerType.Debuff;
        bool negativeStat = args.Amount < 0
            && def.PowerId is HotPowerId.StrengthPower or HotPowerId.DexterityPower or HotPowerId.FocusPower
            && args.ActorSlot != args.TargetSlot && (args.ActorSlot != 0xFF || args.IsCardBlock);
        if (!debuff && !negativeStat)
            return;

        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, powers.EnemyDamageSlot);
        if ((tracking.Current & TormentorCountMask) == TormentorCountMask)
            return;

        tracking.Current += TormentorCountIncrement;
        if (s.Player.CurrentHp <= 0)
            return;

        _resolvingTormentor = true;
        try
        {
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, 0, args.TargetSlot, powers.BurnDefId, 1);
        }
        finally
        {
            _resolvingTormentor = false;
        }
    }
}
