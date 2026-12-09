using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static IEnumerable<CodeInstruction> TrackSkittishFirstHit(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var attackMask = AccessTools.DeclaredField(typeof(HotExecScratch), nameof(HotExecScratch.AttackUnblockedEnemyMask));
        var damageResult = AccessTools.Inner(typeof(HotCombatEngine), "HotDamageResult");
        var unblocked = AccessTools.PropertyGetter(damageResult, "Unblocked");
        var source = AccessTools.Inner(typeof(HotCombatEngine), "HotDamageSource");
        var powered = AccessTools.PropertyGetter(source, "Powered");
        var cardDef = AccessTools.PropertyGetter(source, "CardDefId");
        int write = code.FindIndex(instruction => instruction.opcode == OpCodes.Stfld && Equals(instruction.operand, attackMask));
        var recordDamage = AccessTools.DeclaredMethod(typeof(HotRelics), "RecordEmotionChipDamageIfEligible");
        int settled = code.FindIndex(instruction => instruction.Calls(recordDamage));
        int check = settled >= 0 ? code.FindIndex(settled + 1, instruction => instruction.Calls(unblocked)) : -1;
        if (check < 0 || check >= write || code[check + 1].opcode != OpCodes.Ldc_I4_0
            || (code[check + 2].opcode != OpCodes.Ble && code[check + 2].opcode != OpCodes.Ble_S)
            || code.FindLastIndex(instruction => instruction.opcode == OpCodes.Stfld && Equals(instruction.operand, attackMask)) != write)
            throw new InvalidOperationException("Could not locate the attack result used by Skittish.");

        // The original write ORs every unblocked hit into the mask. Keep the first result instead.
        CodeInstruction originalWrite = code[write];
        code[write] = new CodeInstruction(OpCodes.Pop).MoveLabelsFrom(originalWrite).MoveBlocksFrom(originalWrite);
        code.Insert(write + 1, new CodeInstruction(OpCodes.Pop));

        CodeInstruction first = new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code[check]).MoveBlocksFrom(code[check]);
        code.InsertRange(check,
        [
            first, new(OpCodes.Call, unblocked), new(OpCodes.Ldarg_3), new(OpCodes.Ldarg_S, (byte)5),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Call, powered),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Call, cardDef),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(RecordSkittishFirstHit))),
        ]);
        return code;
    }

    private static void RecordSkittishFirstHit(int unblocked, HotExecScratch scratch, byte targetSlot, bool powered, ushort cardDefId)
    {
        if (!scratch.AttackActive || targetSlot < 3 || !powered || cardDefId == 0)
            return;

        uint targetBit = 1u << (targetSlot - 3);
        // Sixteen enemy slots leave the upper half of this scoped mask available for first-hit markers.
        uint seen = targetBit << HotLimits.MaxEnemies;
        if ((scratch.AttackUnblockedEnemyMask & seen) != 0)
            return;

        scratch.AttackUnblockedEnemyMask |= seen;
        if (unblocked > 0)
            scratch.AttackUnblockedEnemyMask |= targetBit;
    }
}
