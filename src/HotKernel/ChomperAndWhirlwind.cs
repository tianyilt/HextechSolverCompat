using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void CaptureChomperMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers.ChomperMoves is not { } moves)
            return;

        foreach (HotMonsterNode node in machine.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;
            // Creature.StunInternal creates this non-attack move after root capture.
            if (node.MoveId == "STUNNED"
                || (state is MoveState move && !move.Intents.Any(intent => intent is AttackIntent or EscapeIntent)))
                moves.Add((monsterDefId, node.NodeId));
        }
    }

    private static int GetChomperDazed(ref CombatHotState s, HotRules rules, int enemySlot)
    {
        if ((uint)enemySlot >= s.EnemyCount || !CanRepeatEnemyMove(ref s, enemySlot)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ChomperMoves is not { } moves)
            return 0;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        return moves.Contains((enemy.MonsterDefId, enemy.CurrentMoveNode)) ? effects.Powers.ChomperDazed : 0;
    }

    private static void ApplyWhirlwindUpgrade(ref CombatHotState s, HotRules rules, int cardIdx, ref int hits)
    {
        if (hits >= 3 && (uint)cardIdx < (uint)s.TotalCardCount
            && rules.Cards[s.Cards[cardIdx].CardDefId].CardId == HotCustomCardId.Whirlwind
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.WhirlwindUpgrade)
            hits *= 2;
    }
}
