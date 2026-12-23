using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static decimal? _twilightBlockAmount;

    private static readonly AccessTools.FieldRef<decimal> LastGainBlockDecimal =
        AccessTools.StaticFieldRefAccess<decimal>(AccessTools.DeclaredField(typeof(HotCombatEngine), "t_lastGainBlockDecimal"));

    private static void InstallTwilightVeil(Harmony harmony)
    {
        Patch(harmony, typeof(HotCombatEngine), "GainBlockInternal", postfix: nameof(MirrorTwilightVeilBlock));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ComputeModifiedBlockDecimal"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(UseTwilightVeilBlockAmount)));
    }

    private static IEnumerable<CodeInstruction> UseTwilightVeilBlockAmount(IEnumerable<CodeInstruction> instructions)
    {
        var convert = AccessTools.DeclaredMethod(typeof(decimal), "op_Implicit", [typeof(int)]);
        var code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(convert));
        if (index < 0 || !code[index - 1].IsLdarg(5))
            throw new InvalidOperationException("Could not locate the solver's starting Block amount.");
        code[index].operand = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ConsumeTwilightVeilBlockAmount));
        return code;
    }

    private static decimal ConsumeTwilightVeilBlockAmount(int baseAmount)
    {
        decimal amount = _twilightBlockAmount ?? baseAmount;
        _twilightBlockAmount = null;
        return amount;
    }

    private static void MirrorTwilightVeilBlock(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte targetSlot)
    {
        if (targetSlot >= 3 || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.EnemyTwilightVeil)
            return;

        decimal amount = LastGainBlockDecimal();
        if (amount <= 0m)
            return;

        Span<byte> enemies = stackalloc byte[HotLimits.MaxEnemies];
        int count = HotCombatEngine.SnapshotLivingEnemies(in s, enemies);
        try
        {
            for (int i = 0; i < count && !scratch.NeedsChoice; i++)
            {
                _twilightBlockAmount = amount;
                HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, (byte)(3 + enemies[i]),
                    0, isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
            }
        }
        finally
        {
            _twilightBlockAmount = null;
            LastGainBlockDecimal() = amount;
        }
    }
}
