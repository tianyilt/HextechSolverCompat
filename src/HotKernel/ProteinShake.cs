using System.Reflection;
using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string ProteinShakeEntryPrefix = "HEXTECH_COMPAT_PROTEIN_SHAKE_";
    [ThreadStatic] private static decimal? _proteinShakeHealRequest;
    [ThreadStatic] private static bool _payingDelayedProteinShakeBlock;

    private static IEnumerable<CodeInstruction> InstallProteinShakeBlockConversion(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo original = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ComputeModifiedBlockDecimal");
        MethodInfo replacement = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ConvertProteinShakeBlock));
        List<CodeInstruction> code = instructions.ToList();
        int index = code.FindIndex(instruction => instruction.Calls(original));
        if (index < 0 || code.FindLastIndex(instruction => instruction.Calls(original)) != index)
            throw new InvalidOperationException("Could not locate the solver's block settlement for Protein Shake.");
        code[index].opcode = OpCodes.Call;
        code[index].operand = replacement;
        return code;
    }

    private static decimal ConvertProteinShakeBlock(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte targetSlot, int baseAmount, bool isCardBlock,
        int cardIdx, ushort cardDefId, bool isUnpowered)
    {
        decimal total = HotCombatEngine.ComputeModifiedBlockDecimal(ref s, ref cold, rules, scratch,
            targetSlot, baseAmount, isCardBlock, cardIdx, cardDefId, isUnpowered);
        if (total <= 0m || targetSlot < 3 || _payingDelayedProteinShakeBlock || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (effects.Enemy & EnemyEffects.ProteinShake) == 0)
            return total;

        ref HotCreature enemy = ref HotCombatEngine.GetCreatureRef(ref s, targetSlot);
        int hpBefore = enemy.CurrentHp;
        decimal request = Math.Min(total, enemy.MaxHp - hpBefore);
        if (request <= 0m || hpBefore <= 0)
            return total;

        int slot = effects.Powers.ProteinShakeSlot;
        int delayedBefore = GetDelayedProteinShakeBlock(ref s, targetSlot, slot);
        decimal? previous = _proteinShakeHealRequest;
        _proteinShakeHealRequest = request;
        try
        {
            // The normal healing prefix uses the unrounded request for enemy coefficients.
            HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, targetSlot, (int)decimal.Ceiling(request));
        }
        finally
        {
            _proteinShakeHealRequest = previous;
        }
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s) || enemy.CurrentHp <= 0)
            return 0m;

        int converted = enemy.CurrentHp - hpBefore + GetDelayedProteinShakeBlock(ref s, targetSlot, slot) - delayedBefore;
        return total - Math.Clamp((decimal)converted, 0m, request);
    }

    private static int AddProteinShakeState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, Dictionary<uint, int> delayed)
    {
        int start = hot.RelicStateCount;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, ProteinShakeEntryPrefix + i,
                i == 0 ? HotHookMask.BeforeSideTurnStart : HotHookMask.None, 0);
            if (i < hot.EnemyCount)
            {
                uint id = hot.Enemies[i].Vital.CombatId;
                hot.RelicStates[slot] = new HotRelicState
                    { Current = delayed.GetValueOrDefault(id), PreviousOrAux = unchecked((int)id) };
            }
        }
        return start;
    }

    private static int GetDelayedProteinShakeBlock(ref CombatHotState s, byte target, int firstSlot)
        => firstSlot < 0 ? 0 : GetEnemyDamageState(ref s, target - 3, firstSlot).Current;

    private static bool TryQueueProteinShakeBlock(ref CombatHotState s, HotRules rules, byte target, int amount, int firstSlot)
    {
        if (firstSlot < 0 || !HotCombatEngine.IsCreatureSlotValid(in s, target))
            return false;
        ref HotEnemy enemy = ref s.Enemies[target - 3];
        if (enemy.Vital.CurrentHp <= 0 || enemy.MonsterDefId >= rules.Monsters.Length
            || HotMonsters.ResolveMonsterId(rules.Monsters[enemy.MonsterDefId]) != HotMonsterId.SkulkingColony)
            return false;

        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, target - 3, firstSlot);
        tracking.Current = (int)Math.Min(int.MaxValue, (long)tracking.Current + amount);
        return true;
    }

    private static void ApplyDelayedProteinShakeBlock(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int firstSlot)
    {
        bool previous = _payingDelayedProteinShakeBlock;
        _payingDelayedProteinShakeBlock = true;
        try
        {
            for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
            {
                byte enemy = s.ActiveEnemyRoster[i];
                ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemy, firstSlot);
                int block = tracking.Current;
                tracking.Current = 0;
                if (block > 0 && s.Enemies[enemy].Vital.CurrentHp > 0)
                    HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, (byte)(3 + enemy), block, isCardBlock: false);
            }
        }
        finally
        {
            _payingDelayedProteinShakeBlock = previous;
        }
    }
}
