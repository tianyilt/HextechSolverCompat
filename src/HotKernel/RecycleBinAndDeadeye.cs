using System.Runtime.CompilerServices;
using HarmonyLib;
using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyEnemyRecycleBin(ref CombatHotState s, HotRules? rules, HotExecScratch scratch)
    {
        if (s.DrawCount < 2 || rules == null
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.EnemyRecycleBin)
            return;

        int start = s.DrawStart;
        int end = start + s.DrawCount;
        int next = 0;
        for (int i = start; i < end; i++)
            if (rules.Cards[s.Cards[i].CardDefId].Type == CardType.Status)
                scratch.ShuffleCards[next++] = s.Cards[i];
        if (next == 0 || next == s.DrawCount)
            return;
        for (int i = start; i < end; i++)
            if (rules.Cards[s.Cards[i].CardDefId].Type != CardType.Status)
                scratch.ShuffleCards[next++] = s.Cards[i];
        for (int i = 0; i < s.DrawCount; i++)
            s.Cards[start + i] = scratch.ShuffleCards[i];
    }

    private static IEnumerable<CodeInstruction> ReplaceFoolPowerTarotIndexer(IEnumerable<CodeInstruction> instructions)
    {
        // Keep MonoMod from emitting the readonly span indexer's required return modifier.
        var indexer = AccessTools.PropertyGetter(typeof(ReadOnlySpan<ushort>), "Item");
        var code = instructions.ToList();
        var call = code.Single(instruction => instruction.Calls(indexer));
        call.operand = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReadFoolPowerTarot));
        return code;
    }

    private static ref ushort ReadFoolPowerTarot(in ReadOnlySpan<ushort> cards, int index)
        => ref Unsafe.AsRef(in cards[index]);

    private static void CaptureDeadeyeDamage(ref CombatHotState s, HotRules rules, HotHookMask hook,
        int powerIdx, ref HotHookArgs args, out (decimal Before, decimal Bonus) __state)
    {
        __state = default;
        if (hook == HotHookMask.ModifyDamageAdditive && args.ActorSlot == 0 && (uint)powerIdx < s.PowerCount
            && rules.Powers[s.Powers[powerIdx].PowerDefId].PowerId == HotPowerId.AimPower
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            __state = (args.DecimalValue, effects.Powers.DeadeyeAimBonus);
    }

    private static void ApplyDeadeyeDamage(ref HotHookArgs args, (decimal Before, decimal Bonus) __state)
    {
        if (__state.Bonus != 0m)
            args.DecimalValue += (args.DecimalValue - __state.Before) * __state.Bonus;
    }
}
