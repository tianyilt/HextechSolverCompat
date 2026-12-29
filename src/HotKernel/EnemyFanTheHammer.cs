using System.Globalization;
using System.Text;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record EnemyFanEffect(int Chance, string Seed, int Act, int Floor)
    {
        public int FirstSlot { get; set; } = -1;
        public HashSet<(ushort Monster, short Node)> EligibleMoves { get; } = [];
        public Dictionary<ushort, HotRelicState> LivePending { get; } = [];
    }

    private static void InstallEnemyFan(Harmony harmony)
    {
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.RollNextMove),
            prefix: nameof(BeforeEnemyFanRoll), postfix: nameof(AfterEnemyFanRoll));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.RollInitialMove), postfix: nameof(AfterEnemyFanInitialRoll));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.PrepareMoveForNextRound),
            prefix: nameof(PrepareEnemyFanMove));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.ForceMonsterMove), prefix: nameof(CancelForcedEnemyFanMove));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.ForceStunnedMove), prefix: nameof(CancelStunnedEnemyFanMove));
        Patch(harmony, typeof(HotMonsters), "PurgeReclaimedEnemySlotState", prefix: nameof(ClearEnemyFanSlot));
    }

    private static void CaptureEnemyFanMoves(ushort monsterDefId, MonsterModel monster,
        MonsterMoveStateMachine liveMachine, HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers.EnemyFan is not { } fan
            || !HextechCombatHooks.IsFanTheHammerStateMachineEligible(liveMachine))
            return;

        foreach (HotMonsterNode node in machine.Nodes)
        {
            if (liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state) && state is MoveState move
                && HextechCombatHooks.IsFanTheHammerMoveEligible(monster, move))
                fan.EligibleMoves.Add((monsterDefId, node.NodeId));
        }

        if (HextechCombatHooks.TryGetPendingFanTheHammerFollowUp(monster, out var pending))
        {
            short current = machine.FindNode(pending!.Current.Id);
            short followUp = machine.FindNode(pending.FollowUp.Id);
            if (current < 0 || followUp < 0)
                throw Unsupported("Fan the Hammer has a queued move outside the compiled state machine");
            fan.LivePending[monsterDefId] = new HotRelicState
            {
                Current = EncodeFanCurrent(monster.Creature.CombatId!.Value, current),
                PreviousOrAux = pending.RunsThisTurn ? followUp + 1 : -(followUp + 1),
            };
        }
    }

    private static void AddEnemyFanState(ref CombatHotState hot, HotRootBuilder.BuilderContext ctx,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, EnemyFanEffect fan)
    {
        if (hot.RelicStateCount + HotLimits.MaxEnemies > HotLimits.MaxRelicStates
            || activeRelics.Count + HotLimits.MaxEnemies > byte.MaxValue)
            throw Unsupported("Fan the Hammer requires solver state slots for the enemy roster");

        fan.FirstSlot = hot.RelicStateCount;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            byte slot = hot.RelicStateCount++;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, $"HEXTECH_COMPAT_ENEMY_FAN_{i}", HotHookMask.None, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);
            if (i < hot.EnemyCount)
                hot.RelicStates[slot] = fan.LivePending.GetValueOrDefault(hot.Enemies[i].MonsterDefId);
        }
    }

    private static EnemyFanEffect? GetEnemyFan(HotRules rules)
        => CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) ? effects.Powers.EnemyFan : null;

    private static int EncodeFanCurrent(uint combatId, short current)
        => unchecked((int)((combatId << 16) | (uint)(current + 1)));

    private static short FanCurrent(in HotRelicState queued) => unchecked((short)queued.Current);

    private static void NormalizeEnemyFanContinuation(StringBuilder text)
    {
        const string field = ";relicCounters=";
        string stamp = text.ToString();
        int start = stamp.IndexOf(field, StringComparison.Ordinal);
        if (start < 0)
            return;
        start += field.Length;
        int end = stamp.IndexOf(';', start);
        if (end < 0)
            end = stamp.Length;
        HashSet<uint> roster = ReadContinuationEnemyRoster(stamp);
        List<string> relics = [];
        SortedDictionary<uint, int> pending = new();
        foreach (string entry in stamp[start..end].Split(','))
        {
            if (!entry.StartsWith("HEXTECH_COMPAT_ENEMY_FAN_", StringComparison.Ordinal))
            {
                relics.Add(entry);
                continue;
            }
            string[] parts = entry.Split('/');
            int followUp = int.Parse(parts[2], CultureInfo.InvariantCulture);
            uint combatId = unchecked((uint)int.Parse(parts[1], CultureInfo.InvariantCulture)) >> 16;
            if (followUp != 0 && roster.Contains(combatId))
                pending[combatId] = followUp;
        }
        text.Remove(start, end - start).Insert(start, string.Join(",", relics));
        text.Append(";hextech_enemy_fan_queue=");
        foreach ((uint combatId, int followUp) in pending)
            text.Append(combatId).Append('/').Append(followUp).Append(',');
    }

    private static bool BeforeEnemyFanRoll(ref CombatHotState s, HotRules rules, int enemySlot, out bool __state)
    {
        __state = false;
        if (GetEnemyFan(rules) is not { } fan || (uint)enemySlot >= (uint)s.EnemyCount)
            return true;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        if ((enemy.Flags & (HotEnemyFlags.NeedsInitialRoll | HotEnemyFlags.SkipNextMove)) != 0 || enemy.SteamPhase != 0)
            return true;

        __state = true;
        ref HotRelicState queued = ref s.RelicStates[fan.FirstSlot + enemySlot];
        bool carry = FanCurrent(in queued) == enemy.CurrentMoveNode + 1 && queued.PreviousOrAux != 0;
        if (carry)
            enemy.CurrentMoveNode = (short)(Math.Abs(queued.PreviousOrAux) - 1);
        queued = default;
        return !carry;
    }

    private static void AfterEnemyFanRoll(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, int enemySlot, bool __state)
    {
        // CombatSolver rolls the next round's intent at the end of the current enemy turn.
        if (__state)
            QueueEnemyFanMove(ref s, ref cold, rules, (byte)enemySlot, s.RoundNumber + 1);
    }

    private static void AfterEnemyFanInitialRoll(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, byte slot)
        => QueueEnemyFanMove(ref s, ref cold, rules, slot,
            s.RoundNumber + (s.CurrentSide == HotCombatSide.Enemy ? 1 : 0));

    private static void QueueEnemyFanMove(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, byte slot, int round)
    {
        if (GetEnemyFan(rules) is not { } fan || !CanRepeatEnemyMove(ref s, slot))
            return;

        ref HotEnemy enemy = ref s.Enemies[slot];
        short current = enemy.CurrentMoveNode;
        if (!IsEnemyFanMoveEligible(in enemy, rules, fan, current)
            || rules.GetMonsterMachine(enemy.MonsterDefId) is not { } machine)
            return;

        HotMonsterNode node = machine.Nodes[current];
        // A freshly entered move has not yet satisfied the native MustPerformOnce condition.
        if (node.MustPerformOnceBeforeRepeat || node.NextNode < 0)
            return;

        int roll = HextechStableRandom.IndexFromRawParts(100,
            fan.Seed, "|act:", fan.Act.ToString(CultureInfo.InvariantCulture),
            "|floor:", fan.Floor.ToString(CultureInfo.InvariantCulture), "|enemy-fan-the-hammer|",
            enemy.Vital.CombatId.ToString(CultureInfo.InvariantCulture), "|",
            round.ToString(CultureInfo.InvariantCulture), "|", node.MoveId);
        if (roll >= fan.Chance)
            return;

        // Advance the actual hot AI stream and move log, then restore the visible first intent.
        enemy.CurrentMoveNode = -1;
        HotMonsters.ResolveTransition(ref s, ref cold, rules, slot, machine,
            HotMonsters.ResolveMonsterId(rules.Monsters[enemy.MonsterDefId]), node.NextNode);
        short followUp = enemy.CurrentMoveNode;
        enemy.CurrentMoveNode = current;
        if (followUp >= 0)
            s.RelicStates[fan.FirstSlot + slot] = new HotRelicState
            {
                Current = EncodeFanCurrent(enemy.Vital.CombatId, current),
                PreviousOrAux = IsEnemyFanMoveEligible(in enemy, rules, fan, followUp) ? followUp + 1 : -(followUp + 1),
            };
    }

    private static bool IsEnemyFanMoveEligible(in HotEnemy enemy, HotRules rules, EnemyFanEffect fan, short node)
        => fan.EligibleMoves.Contains((enemy.MonsterDefId, node))
            && !HextechCombatHooks.WouldRepeatFinalKnowledgeDemonCurse(
                rules.GetMonsterMachine(enemy.MonsterDefId)!.Nodes[node].MoveId, enemy.AiRegs[0]);

    private static void ExecuteEnemyFanFollowUp(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int enemySlot)
    {
        if (GetEnemyFan(rules) is not { } fan || (uint)enemySlot >= (uint)s.EnemyCount
            || scratch.NeedsChoice || !CanRepeatEnemyMove(ref s, enemySlot))
            return;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        ref HotRelicState queued = ref s.RelicStates[fan.FirstSlot + enemySlot];
        if (FanCurrent(in queued) != enemy.CurrentMoveNode + 1 || queued.PreviousOrAux <= 0)
            return;

        short followUp = (short)(queued.PreviousOrAux - 1);
        // A negative Current records the performed follow-up for the vanilla prepare path.
        queued = new HotRelicState { Current = -(followUp + 1) };
        enemy.CurrentMoveNode = followUp;
        HotMonsters.ExecuteMonsterMove(ref s, ref cold, rules, scratch, enemySlot);
    }

    private static void PrepareEnemyFanMove(ref CombatHotState s, HotRules rules, int enemySlot, ref short performedMoveNode)
    {
        if (GetEnemyFan(rules) is not { } fan || (uint)enemySlot >= (uint)s.EnemyCount)
            return;
        ref HotRelicState queued = ref s.RelicStates[fan.FirstSlot + enemySlot];
        if (FanCurrent(in queued) >= 0)
            return;
        short followUp = (short)(-queued.Current - 1);
        if (s.Enemies[enemySlot].CurrentMoveNode == followUp)
            performedMoveNode = followUp;
        queued = default;
    }

    private static void CancelForcedEnemyFanMove(ref CombatHotState s, HotRules rules, byte slot,
        string moveId, bool forceTransition)
    {
        if (GetEnemyFan(rules) is { } fan && rules.GetMonsterMachine(s.Enemies[slot].MonsterDefId) is { } machine
            && (forceTransition || !HotMonsters.IsMoveTransitionBlocked(in s, machine, slot))
            && machine.FindNode(moveId) >= 0)
            s.RelicStates[fan.FirstSlot + slot] = default;
    }

    private static void CancelStunnedEnemyFanMove(ref CombatHotState s, HotRules rules, byte slot)
    {
        if (GetEnemyFan(rules) is { } fan && rules.GetMonsterMachine(s.Enemies[slot].MonsterDefId) is { } machine
            && !HotMonsters.IsMoveTransitionBlocked(in s, machine, slot))
            s.RelicStates[fan.FirstSlot + slot] = default;
    }

    private static void ClearEnemyFanSlot(ref CombatHotState s, HotRules rules, byte reclaimedSlot)
    {
        if (GetEnemyFan(rules) is { } fan)
            s.RelicStates[fan.FirstSlot + reclaimedSlot] = default;
    }
}
