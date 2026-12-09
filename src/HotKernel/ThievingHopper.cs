using System.Globalization;
using System.Text;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string HopperStatePrefix = "HEXTECH_COMPAT_HOPPER_";
    private const string HopperEscape = ThievingHopperEnemyHex.EscapeMoveId;

    private sealed record HopperEffect(string[] HashPrefix, HashSet<uint> LivePending)
    {
        public int FirstSlot { get; set; }
        public HashSet<(ushort Monster, short Node)> EligibleMoves { get; } = [];
        public HashSet<ushort> ProtectedMonsters { get; } = [];
    }

    private static void InstallHopper(Harmony harmony)
    {
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.RollNextMove), postfix: nameof(AfterHopperRoll));
        Patch(harmony, typeof(HotMonsters), nameof(HotMonsters.RollInitialMove), postfix: nameof(AfterHopperInitialRoll));
    }

    private static HopperEffect? GetHopper(HotRules rules)
        => CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) ? effects.Powers.Hopper : null;

    private static void CaptureHopperMoves(ushort monsterDefId, MonsterModel monster, MonsterMoveStateMachine liveMachine,
        ref HotMonsterMachine machine)
    {
        if (_capture?.Effects.Powers.Hopper is not { } hopper)
            return;
        if (ThievingHopperEnemyHex.IsTrainingDummy(monster))
            hopper.ProtectedMonsters.Add(monsterDefId);

        foreach (HotMonsterNode node in machine.Nodes)
        {
            liveMachine.States.TryGetValue(node.MoveId, out MonsterState? state);
            if (state == null && monster.NextMove?.Id == node.MoveId)
                state = monster.NextMove;
            if (state is MoveState move && node.MoveId != HopperEscape
                && !move.Intents.Any(intent => intent.IntentType is IntentType.Escape or IntentType.Stun))
                hopper.EligibleMoves.Add((monsterDefId, node.NodeId));
        }

        if (machine.FindNode(HopperEscape) >= 0)
            return;
        short escape = checked((short)machine.Nodes.Length);
        var escapeNode = new HotMonsterNode
        {
            NodeId = escape, MoveId = HopperEscape, NodeKind = HotMonsterNodeKind.Move,
            BaseDamage = 0, Repeats = 0, NextNode = escape, RemovesOwnerOnMove = true,
            BranchTargets = [], BranchWeights = [], BranchRepeatTypes = [], BranchMaxTimes = [], BranchCooldowns = [],
            Cooldown = 0, MustPerformOnceBeforeRepeat = false, CannotRepeat = false,
            ConditionalKind = HotMonsterConditionalKind.None, MoveEffects = [],
        };
        var ids = new Dictionary<string, short>(machine.NodeById, StringComparer.Ordinal) { [HopperEscape] = escape };
        machine = new HotMonsterMachine
        {
            MonsterDefId = machine.MonsterDefId, MonsterEntry = machine.MonsterEntry, InitialNode = machine.InitialNode,
            Nodes = [.. machine.Nodes, escapeNode], NodeById = ids,
        };
    }

    private static void AddHopperState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, HextechMayhemModifier modifier, HopperEffect hopper)
    {
        ctx.EnsurePowerDef(ModelDb.Power<SwipePower>());
        _canonicalPowers ??= ModelDb.AllPowers.ToDictionary(power => power.Id.Entry, StringComparer.Ordinal);
        hopper.FirstSlot = hot.RelicStateCount;
        for (int slot = 0; slot < HotLimits.MaxEnemies; slot++)
        {
            int index = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                HopperStatePrefix + slot, slot == 0 ? HotHookMask.AfterDamageReceived : HotHookMask.None, 0);
            if (slot >= hot.EnemyCount)
                continue;
            ref HotEnemy enemy = ref hot.Enemies[slot];
            uint id = enemy.Vital.CombatId;
            int status = modifier.CombatTracking.GlobalProcsThisCombat.GetValueOrDefault(ThievingHopperEnemyHex.TheftKey(id)) > 0
                ? -1 : hopper.LivePending.Contains(id) ? enemy.CurrentMoveNode + 1 : 0;
            hot.RelicStates[index] = new HotRelicState { Current = status, PreviousOrAux = unchecked((int)id) };
        }
    }

    private static bool CanHopperSteal(ref CombatHotState s, HotRules rules, int slot, HopperEffect hopper)
    {
        if ((uint)slot >= s.EnemyCount)
            return false;
        ref HotEnemy enemy = ref s.Enemies[slot];
        byte owner = (byte)(slot + 3);
        return enemy.Vital.CurrentHp > 0
            && (enemy.Flags & (HotEnemyFlags.Stunned | HotEnemyFlags.SkipNextMove)) == 0
            && !hopper.ProtectedMonsters.Contains(enemy.MonsterDefId)
            && (!rules.IsBossEncounter || IsHopperSecondaryEnemy(in s, rules, owner))
            && hopper.EligibleMoves.Contains((enemy.MonsterDefId, enemy.CurrentMoveNode))
            && HotCombatEngine.GetPowerAmountById(in s, rules, owner, HotPowerId.AsleepPower) == 0
            && HotCombatEngine.GetPowerAmountById(in s, rules, owner, HotPowerId.SlumberPower) == 0
            && HotCombatEngine.GetPowerAmountById(in s, rules, owner, HotPowerId.MinionPower) == 0;
    }

    private static bool IsHopperSecondaryEnemy(in CombatHotState s, HotRules rules, byte owner)
    {
        for (int i = 0; i < s.PowerCount; i++)
        {
            ref readonly HotPower state = ref s.Powers[i];
            if (state.OwnerSlot == owner
                && _canonicalPowers!.TryGetValue(rules.Powers[state.PowerDefId].Entry, out PowerModel? power)
                && power.OwnerIsSecondaryEnemy)
                return true;
        }
        return false;
    }

    private static ref HotRelicState HopperState(ref CombatHotState s, int slot, HopperEffect hopper)
    {
        ref HotRelicState state = ref s.RelicStates[hopper.FirstSlot + slot];
        int id = unchecked((int)s.Enemies[slot].Vital.CombatId);
        if (state.PreviousOrAux != id)
            state = new HotRelicState { PreviousOrAux = id };
        return ref state;
    }

    private static void AfterHopperRoll(ref CombatHotState s, HotRules rules, int enemySlot)
    {
        if (GetHopper(rules) is { } hopper)
            PlanHopperTheft(ref s, rules, enemySlot, hopper, preserveExisting: false);
    }

    private static void AfterHopperInitialRoll(ref CombatHotState s, HotRules rules, byte slot)
        => AfterHopperRoll(ref s, rules, slot);

    private static void PlanHopperTheft(ref CombatHotState s, HotRules rules, int slot, HopperEffect hopper, bool preserveExisting)
    {
        if ((uint)slot >= s.EnemyCount)
            return;
        ref HotRelicState state = ref HopperState(ref s, slot, hopper);
        if (state.Current < 0)
            return;

        ref HotEnemy enemy = ref s.Enemies[slot];
        int planned = enemy.CurrentMoveNode + 1;
        if (preserveExisting && state.Current == planned)
            return;

        state.Current = CanHopperSteal(ref s, rules, slot, hopper)
            && ThievingHopperEnemyHex.IsBelowTheftThreshold(enemy.Vital.CurrentHp, enemy.Vital.MaxHp) ? planned : 0;
    }

    private static bool BeforeHopperMove(ref CombatHotState s, HotRules rules, int enemySlot, out bool theftPlanned)
    {
        theftPlanned = false;
        if (GetHopper(rules) is not { } hopper || (uint)enemySlot >= s.EnemyCount)
            return true;

        ref HotEnemy enemy = ref s.Enemies[enemySlot];
        if (enemy.Vital.CurrentHp > 0 && enemy.CurrentMoveNode >= 0
            && rules.GetMonsterMachine(enemy.MonsterDefId)?.FindNode(HopperEscape) == enemy.CurrentMoveNode)
        {
            HotMonsters.CreatureEscaped(ref s, rules, (byte)enemySlot);
            return false;
        }

        ref HotRelicState state = ref HopperState(ref s, enemySlot, hopper);
        theftPlanned = state.Current > 0 && state.Current == enemy.CurrentMoveNode + 1;
        return true;
    }

    private static void AfterHopperMove(ref CombatHotState s, HotRules rules, HotExecScratch scratch, int enemySlot, bool theftPlanned)
    {
        if (!theftPlanned || scratch.NeedsChoice || s.Player.CurrentHp <= 0 || GetHopper(rules) is not { } hopper
            || !CanHopperSteal(ref s, rules, enemySlot, hopper))
            return;

        Span<int> candidates = stackalloc int[HotLimits.MaxCards];
        int count = 0;
        int best = int.MaxValue;
        CollectHopperCards(in s, rules, s.DrawStart, s.DrawCount, candidates, ref count, ref best);
        CollectHopperCards(in s, rules, s.DiscardStart, s.DiscardCount, candidates, ref count, ref best);
        if (count == 0)
            return;

        uint id = s.Enemies[enemySlot].Vital.CombatId;
        int selected = HextechStableRandom.IndexFromRawParts(count,
            [.. hopper.HashPrefix, "|hopper-card|", id.ToString(CultureInfo.InvariantCulture)]);
        int cardIndex = candidates[selected];
        HotCard stolen = s.Cards[cardIndex];
        HotPiles.RemoveCard(ref s, cardIndex);
        s.OutstandingStolenCards++;
        RemoveMindToMatterDeckCard(ref s, rules);
        HopperState(ref s, enemySlot, hopper).Current = -1;

        byte owner = (byte)(enemySlot + 3);
        int previousCount = s.PowerCount;
        HotCombatEngine.AddPowerInstance(ref s, rules, owner, owner, rules.GetPowerDefId(HotPowerId.SwipePower),
            1, aux0: stolen.CardDefId, aux1: 0, auxCardUid: stolen.CardUid);
        if (s.PowerCount > previousCount)
            s.Powers[s.PowerCount - 1].TargetSlot = 0;
        s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
        HotMonsters.ForceMonsterMove(ref s, rules, (byte)enemySlot, HopperEscape, forceTransition: true);
    }

    private static void CollectHopperCards(in CombatHotState s, HotRules rules, int start, int length,
        Span<int> candidates, ref int count, ref int best)
    {
        for (int i = start; i < start + length; i++)
        {
            ref readonly HotCard card = ref s.Cards[i];
            if ((card.Flags & HotCardFlags.HasDeckVersion) == 0)
                continue;
            CardRarity rarity = rules.Cards[card.CardDefId].Rarity;
            bool imbued = card.EnchId != 0 && rules.Enchantments[card.EnchId].EnchantmentId == HotEnchantmentId.Imbued;
            int tier = imbued ? 3 : rarity switch
            {
                CardRarity.Uncommon => 0,
                CardRarity.Common or CardRarity.Rare or CardRarity.Event => 1,
                CardRarity.Basic or CardRarity.Quest => 2,
                CardRarity.Ancient => 3,
                _ => 4,
            };
            if (tier > best)
                continue;
            if (tier < best)
            {
                best = tier;
                count = 0;
            }
            candidates[count++] = i;
        }
    }

    private static void NormalizeHopperContinuation(StringBuilder text)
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
            if (!entry.StartsWith(HopperStatePrefix, StringComparison.Ordinal))
            {
                relics.Add(entry);
                continue;
            }
            string[] parts = entry.Split('/');
            int status = int.Parse(parts[1], CultureInfo.InvariantCulture);
            uint id = unchecked((uint)int.Parse(parts[2], CultureInfo.InvariantCulture));
            if (status != 0 && roster.Contains(id))
                pending[id] = Math.Sign(status);
        }
        text.Remove(start, end - start).Insert(start, string.Join(",", relics));
        text.Append(";hextech_hopper=");
        foreach ((uint id, int status) in pending)
            text.Append(id).Append('/').Append(status).Append(',');
    }
}
