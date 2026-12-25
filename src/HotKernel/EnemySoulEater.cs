using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record EnemySoulEaterEffect(Dictionary<uint, int> InitialMaxHp, HashSet<uint> InfiniteDisplay);

    private static EnemySoulEaterEffect CaptureEnemySoulEater(CombatState state)
    {
        var initialMaxHp = new Dictionary<uint, int>();
        var infiniteDisplay = new HashSet<uint>();
        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.CombatId is not uint id)
                continue;
            initialMaxHp[id] = enemy.MonsterMaxHpBeforeModification ?? enemy.Monster?.MaxInitialHp ?? 0;
            if (enemy.HpDisplay is HpDisplay.InfiniteWithNumbers or HpDisplay.InfiniteWithoutNumbers)
                infiniteDisplay.Add(id);
        }
        return new(initialMaxHp, infiniteDisplay);
    }

    private static void InstallEnemySoulEater(Harmony harmony)
        => harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine),
                nameof(HotCombatEngine.DispatchAfterDeathNonPlayerAndDominion)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(IncludeEnemySoulEaterBeforeDominion)));

    private static IEnumerable<CodeInstruction> IncludeEnemySoulEaterBeforeDominion(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        var dominion = AccessTools.PropertyGetter(typeof(HotRules), nameof(HotRules.Dominion));
        int index = code.FindIndex(instruction => instruction.Calls(dominion)) - 1;
        if (index < 0 || code[index].opcode != OpCodes.Ldarg_2)
            throw new InvalidOperationException("Could not locate the modifier AfterDeath boundary before the dominion.");

        LocalBuilder trueDeath = generator.DeclareLocal(typeof(bool));
        var first = new CodeInstruction(OpCodes.Ldarg_0);
        first.labels.AddRange(code[index].labels);
        first.blocks.AddRange(code[index].blocks);
        code[index].labels.Clear();
        code[index].blocks.Clear();
        code.InsertRange(index, [first, new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Ldloc, trueDeath),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ApplyEnemySoulEater)))]);
        code.InsertRange(0, [new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_S, (byte)4),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(IsEnemySoulEaterDeath))),
            new(OpCodes.Stloc, trueDeath)]);
        return code;
    }

    private static bool IsEnemySoulEaterDeath(in CombatHotState s, HotRules rules, in HotHookArgs args)
        => args.TargetSlot >= 3
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.EnemySoulEater != null
            && HotMonsters.ShouldEnemyBeRemovedFromCombatAfterDeath(in s, rules, args.TargetSlot);

    private static void ApplyEnemySoulEater(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, ref HotHookArgs args, bool trueDeath)
    {
        int deadSlot = args.TargetSlot - 3;
        if (!trueDeath || (uint)deadSlot >= s.EnemyCount || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.EnemySoulEater is not { } soulEater
            || !HotMonsters.ShouldEnemyBeRemovedFromCombatAfterDeath(in s, rules, args.TargetSlot))
            return;

        HotEnemy dead = s.Enemies[deadSlot];
        int rewardMaxHp = dead.Vital.MaxHp;
        if (rewardMaxHp >= HotMonsters.InfiniteHpSentinel || soulEater.InfiniteDisplay.Contains(dead.Vital.CombatId))
        {
            int initial = soulEater.InitialMaxHp.GetValueOrDefault(dead.Vital.CombatId,
                rules.Monsters[dead.MonsterDefId].MaxInitialHp);
            if (initial > 0)
                rewardMaxHp = Math.Min(rewardMaxHp, initial);
        }

        int amount = SoulEaterEnemyHex.ResolveMaxHpGain(rewardMaxHp);
        for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (slot != deadSlot && (s.Enemies[slot].Vital.Flags & HotCreatureFlags.Alive) != 0)
                HotCombatEngine.GainMaxHp(ref s, ref cold, rules, scratch, (byte)(slot + 3), amount);
        }
    }
}
