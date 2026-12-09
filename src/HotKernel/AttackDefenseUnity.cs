using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private delegate int AdjustUnityDamage(in CombatHotState state, byte slot, HotMonsterId monster, string move, int damage);
    private delegate int ResolveUnityRepeats(in CombatHotState state, byte slot, HotMonsterDef def,
        HotMonsterId monster, string move, int repeats);
    private delegate decimal ComputeUnityDamage(ref CombatHotState state, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte dealer, byte target, int damage, bool powered, int cardIndex, ushort cardDef, bool capOnly);

    private static class UnityDamage
    {
        internal static readonly AdjustUnityDamage Adjust = AccessTools.DeclaredMethod(typeof(HotMonsters),
            "AdjustMonsterMoveDamage").CreateDelegate<AdjustUnityDamage>();
        internal static readonly ResolveUnityRepeats Repeats = AccessTools.DeclaredMethod(typeof(HotMonsters),
            "ResolveAttackRepeats").CreateDelegate<ResolveUnityRepeats>();
        internal static readonly ComputeUnityDamage Compute = AccessTools.DeclaredMethod(typeof(HotCombatEngine),
            "ComputeModifiedDamage").CreateDelegate<ComputeUnityDamage>();
    }

    private static void CaptureUnityAttackMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers.UnityAttackMoves is not { } moves)
            return;
        foreach (HotMonsterNode node in machine.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;
            if (state is MoveState move && !move.Intents.Any(intent => intent is EscapeIntent)
                && move.Intents.OfType<AttackIntent>().Any(attack => attack.DamageCalc != null))
                moves.Add((monsterDefId, node.NodeId));
        }
    }

    private static int PreviewUnityBlock(ref CombatHotState state, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int enemySlot)
    {
        if ((uint)enemySlot >= state.EnemyCount || !CanRepeatEnemyMove(ref state, enemySlot)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.UnityAttackMoves is not { } moves)
            return 0;

        ref HotEnemy enemy = ref state.Enemies[enemySlot];
        if (!moves.Contains((enemy.MonsterDefId, enemy.CurrentMoveNode)))
            return 0;

        var node = rules.GetMonsterMachine(enemy.MonsterDefId)!.Nodes[enemy.CurrentMoveNode];
        HotMonsterDef monster = rules.Monsters[enemy.MonsterDefId];
        HotMonsterId monsterId = HotMonsters.ResolveMonsterId(monster);
        byte slot = (byte)enemySlot;
        byte dealer = (byte)(3 + slot);
        int total = 0;
        foreach (HotMonsterAttack attack in node.Attacks)
        {
            int damage = UnityDamage.Adjust(in state, slot, monsterId, node.MoveId, attack.BaseDamage);
            int repeats = UnityDamage.Repeats(in state, slot, monster, monsterId, node.MoveId, attack.Repeats);
            damage = DualWieldBaseDamage(damage, rules);
            repeats = DualWieldHitCount(repeats, rules);
            decimal modified = UnityDamage.Compute(ref state, ref cold, rules, scratch, dealer, 0, damage, true, -1, 0, false);
            if (modified > 0 && (state.ActiveHookMask & (ulong)HotHookMask.ModifyDamageCap) != 0)
            {
                HotHookArgs args = new()
                {
                    ActorSlot = dealer, TargetSlot = 0, IsPoweredAttack = true,
                    BoolFlag = true, DecimalValue = modified,
                };
                HotCombatEngine.DispatchHooks(ref state, ref cold, rules, scratch, HotHookMask.ModifyDamageCap, ref args);
                modified = args.DecimalValue;
            }
            total += Math.Max(0, (int)modified) * repeats;
        }
        return total;
    }
}
