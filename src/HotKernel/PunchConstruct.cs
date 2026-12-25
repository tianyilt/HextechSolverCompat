using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void CapturePunchConstructMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers is not { PunchConstructMoves: { } moves } powers)
            return;
        foreach (HotMonsterNode node in machine.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;
            if (state is MoveState move && !move.Intents.Any(intent => intent is EscapeIntent)
                && (move.Intents.Any(intent => intent is DefendIntent)
                    || (powers.UnityAttackMoves?.Contains((monsterDefId, node.NodeId)) ?? false)))
                moves.Add((monsterDefId, node.NodeId));
        }
    }

    private static bool HasPunchConstructArtifact(in CombatHotState s, HotRules rules, int enemySlot)
    {
        if ((uint)enemySlot >= s.EnemyCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PunchConstructMoves is not { } moves)
            return false;

        ref readonly HotEnemy enemy = ref s.Enemies[enemySlot];
        return moves.Contains((enemy.MonsterDefId, enemy.CurrentMoveNode));
    }
}
