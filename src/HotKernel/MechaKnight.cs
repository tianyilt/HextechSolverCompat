using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void CaptureMechaKnightMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers.MechaKnightMoves is not { } moves)
            return;

        foreach (HotMonsterNode node in machine.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;
            if (state is MoveState move && move.Intents.Any(intent => intent is AttackIntent)
                && !move.Intents.Any(intent => intent is EscapeIntent))
                moves.Add((monsterDefId, node.NodeId));
        }
    }

    private static bool HasMechaKnightBurn(in CombatHotState s, HotRules rules, int enemySlot)
    {
        if ((uint)enemySlot >= s.EnemyCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.MechaKnightMoves is not { } moves)
            return false;

        ref readonly HotEnemy enemy = ref s.Enemies[enemySlot];
        return moves.Contains((enemy.MonsterDefId, enemy.CurrentMoveNode));
    }
}
