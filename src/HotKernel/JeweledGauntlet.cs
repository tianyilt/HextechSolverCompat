using System.Globalization;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record JeweledGauntletEffect(int Chance, string Seed, int Act, int Floor)
    {
        public HashSet<(ushort Monster, short Node)> RepeatableMoves { get; } = new();
    }

    [ThreadStatic] private static bool _repeatingEnemyMove;

    private static void InstallJeweledGauntlet(Harmony harmony)
    {
        Type builder = AccessTools.Inner(typeof(HotRootBuilder), "BuilderContext");
        Patch(harmony, builder, "CompileMonsterMachine", postfix: nameof(CaptureRepeatableMoves));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.ExecuteMonsterMove),
            prefix: nameof(PlanEnemyRepeat), postfix: nameof(RepeatEnemyMove));
        InstallEnemyFan(harmony);
    }

    private static void CaptureRepeatableMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine __result)
    {
        CaptureEnemyFanMoves(monsterDefId, monster, liveMachine, __result);
        if (_capture?.Effects.JeweledGauntlet is not { } effect)
            return;

        foreach (HotMonsterNode node in __result.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;

            if (state is MoveState move
                && move.Id is not ("RESPAWN_MOVE" or "REVIVE_MOVE")
                && !(monster is TheInsatiable && move.Id == "LIQUIFY_GROUND_MOVE")
                && HextechCombatHooks.AreJeweledGauntletIntentsRepeatable(move.Intents))
                effect.RepeatableMoves.Add((monsterDefId, node.NodeId));
        }
    }

    private static void PlanEnemyRepeat(ref CombatHotState s, HotRules rules, int enemySlot,
        out (short RepeatNode, int CeremonialStrength) __state)
    {
        CaptureCeremonialMove(ref s, rules, enemySlot, out int ceremonialStrength);
        __state = (-1, ceremonialStrength);
        if (_repeatingEnemyMove || (uint)enemySlot >= (uint)s.EnemyCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.JeweledGauntlet is not { } effect)
            return;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        short node = enemy.CurrentMoveNode;
        if (enemy.SteamPhase != 0 || !CanRepeatEnemyMove(ref s, enemySlot)
            || !effect.RepeatableMoves.Contains((enemy.MonsterDefId, node)))
            return;

        string moveId = rules.GetMonsterMachine(enemy.MonsterDefId)!.Nodes[node].MoveId;
        if (effects.JeweledGauntlet != null
            && HextechCombatHooks.WouldRepeatFinalKnowledgeDemonCurse(moveId, enemy.AiRegs[0]))
            return;

        int roll = HextechStableRandom.IndexFromRawParts(100,
            effect.Seed, "|act:", effect.Act.ToString(CultureInfo.InvariantCulture),
            "|floor:", effect.Floor.ToString(CultureInfo.InvariantCulture),
            "|", "enemy-jeweled-gauntlet-repeat",
            "|", enemy.Vital.CombatId.ToString(CultureInfo.InvariantCulture),
            "|", s.RoundNumber.ToString(CultureInfo.InvariantCulture), "|", moveId);
        if (roll < effect.Chance)
            __state.RepeatNode = node;
    }

    private static bool CanRepeatEnemyMove(ref CombatHotState s, int enemySlot)
    {
        const HotCreatureFlags present = HotCreatureFlags.Alive | HotCreatureFlags.ActiveInRoster;
        return (s.Player.Flags & HotCreatureFlags.Alive) != 0
            && (s.Enemies[enemySlot].Vital.Flags & present) == present;
    }

    private static void RepeatEnemyMove(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int enemySlot, (short RepeatNode, int CeremonialStrength) __state)
    {
        GrantCeremonialStrength(ref s, ref cold, rules, scratch, enemySlot, __state.CeremonialStrength);
        if (_repeatingEnemyMove)
            return;

        if (__state.RepeatNode >= 0 && !scratch.NeedsChoice && enemySlot < s.EnemyCount
            && s.Enemies[enemySlot].CurrentMoveNode == __state.RepeatNode && s.Enemies[enemySlot].SteamPhase == 0
            && CanRepeatEnemyMove(ref s, enemySlot))
        {
            _repeatingEnemyMove = true;
            try
            {
                HotMonsters.ExecuteMonsterMove(ref s, ref cold, rules, scratch, enemySlot);
            }
            finally
            {
                _repeatingEnemyMove = false;
            }
        }

        ExecuteEnemyFanFollowUp(ref s, ref cold, rules, scratch, enemySlot);
    }

    private static void CaptureCeremonialMove(ref CombatHotState s, HotRules rules, int enemySlot, out int __state)
    {
        __state = 0;
        if ((uint)enemySlot >= s.EnemyCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.CeremonialStrength <= 0)
            return;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        if ((enemy.Vital.Flags & HotCreatureFlags.Alive) == 0)
            return;
        var machine = rules.GetMonsterMachine(enemy.MonsterDefId);
        if (machine != null && (uint)enemy.CurrentMoveNode < machine.Nodes.Length
            && machine.Nodes[enemy.CurrentMoveNode].Attacks.Length > 0)
            __state = effects.Powers.CeremonialStrength;
    }

    private static void GrantCeremonialStrength(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int enemySlot, int __state)
    {
        const HotCreatureFlags present = HotCreatureFlags.Alive | HotCreatureFlags.ActiveInRoster;
        if (__state <= 0 || scratch.NeedsChoice || (uint)enemySlot >= s.EnemyCount
            || (s.Enemies[enemySlot].Vital.Flags & present) != present)
            return;

        byte target = (byte)(3 + enemySlot);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target, HotPowerId.StrengthPower, __state);
    }
}
