using System.Globalization;
using System.Runtime.CompilerServices;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const int MikaelTrackingSlots = HotLimits.MaxEnemies + 3;
    private readonly record struct MikaelCardPlay(ushort Uid, int PlayIndex, long TargetId);

    private sealed record CleanseRules(bool[] NegativeDebuffs, bool[] CustomRemoval);
    private static readonly ConditionalWeakTable<HotRules, CleanseRules> MikaelPowerRules = new();
    private static Dictionary<string, PowerModel>? _canonicalPowers;
    [ThreadStatic] private static List<MikaelCardPlay>? _mikaelCardPlays;

    private static void InstallSoulAndEnemyEffects(Harmony harmony)
    {
        Patch(harmony, typeof(HotRelics), nameof(HotRelics.DispatchRelicHook), prefix: nameof(DispatchForgottenSoul));
        Patch(harmony, typeof(HotCombatEngine), "ResolveMovedCardInPlay",
            prefix: nameof(BeginMikaelCardPlay), finalizer: nameof(EndMikaelCardPlay));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchHooks),
            prefix: nameof(CaptureMikaelCardPlay), postfix: nameof(AfterMikaelDamage));
        Patch(harmony, typeof(HotMonsters), "ApplyAfterCreatureAddedHooks", postfix: nameof(ResetMikaelOnSpawn));
        Patch(harmony, typeof(HotMonsters), "ResolveReviveMove", postfix: nameof(ApplyKingOnBossRevival));
    }

    private static void AddSoulAndEnemyBranchState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        var capture = _capture!;
        if (capture.Effects.ForgottenSoulEntry is { } soulEntry)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == soulEntry);
            if (index < 0)
                throw Unsupported("Forgotten Soul definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, soulEntry, HotHookMask.ModifyCardPlayResultLocation, false);
        }

        if (capture.Effects.MikaelLimit == 0)
            return;

        if (hot.RelicStateCount + MikaelTrackingSlots > HotLimits.MaxRelicStates
            || activeRelics.Count + MikaelTrackingSlots > byte.MaxValue)
            throw Unsupported("Mikael's Blessing requires solver state slots");

        byte first = hot.RelicStateCount;
        var tracking = capture.Modifier!.CombatTracking;
        for (int i = 0; i < MikaelTrackingSlots; i++)
        {
            byte slot = hot.RelicStateCount++;
            ushort defId = checked((ushort)ctx.Relics.Count);
            string entry = "HEXTECH_COMPAT_MIKAEL_" + i.ToString("D2", CultureInfo.InvariantCulture);
            HotHookMask hooks = i == 0
                ? HotHookMask.BeforeCardPlayed | HotHookMask.AfterDamageReceived : HotHookMask.None;
            ctx.Relics.Add(CreateBridgeRelic(defId, entry, hooks, true));
            activeRelics.Add(new HotActiveRelic(defId, slot));
            activeRelicDefIds.Add(defId);
            if (i < hot.EnemyCount)
                hot.RelicStates[slot].Current = tracking.MikaelsBlessingTriggers.GetValueOrDefault(hot.Enemies[i].Vital.CombatId);
        }

        if (tracking.LastEnemyThresholdTriggerKey is { } key)
        {
            string[] parts = key.Split(':', 5);
            if (parts.Length != 5 || !uint.TryParse(parts[0], out uint target)
                || !int.TryParse(parts[1], out int hp) || !int.TryParse(parts[2], out int damage))
                throw Unsupported("Mikael's Blessing could not capture its last damage event");

            int keySlot = first + HotLimits.MaxEnemies;
            int dealer = parts[3] == "none" ? -1 : unchecked((int)uint.Parse(parts[3], CultureInfo.InvariantCulture));
            hot.RelicStates[keySlot] = new HotRelicState { Current = unchecked((int)target), PreviousOrAux = hp };
            hot.RelicStates[keySlot + 1] = new HotRelicState { Current = damage, PreviousOrAux = dealer };
            hot.RelicStates[keySlot + 2] = ToMikaelCardState(ParseMikaelCardKey(parts[4]));
        }

        _capture = capture with { Effects = capture.Effects with { MikaelSlot = first } };
    }

    private static HotRelicDef CreateBridgeRelic(ushort id, string entry, HotHookMask hook, bool stateful) => new()
    {
        DefId = id,
        Entry = entry,
        HookMask = hook,
        IsStateful = stateful,
        IsTracked = false,
        CanHealPlayer = false,
        CanGenerateUnknown = false,
    };

    private static void CaptureMikaelPowerRules(HotRules rules)
    {
        _canonicalPowers ??= ModelDb.AllPowers.ToDictionary(power => power.Id.Entry, StringComparer.Ordinal);
        var negative = new bool[rules.Powers.Length];
        var customRemoval = new bool[rules.Powers.Length];
        for (int i = 1; i < rules.Powers.Length; i++)
        {
            if (!_canonicalPowers.TryGetValue(rules.Powers[i].Entry, out PowerModel? power))
            {
                customRemoval[i] = true;
                continue;
            }
            negative[i] = power.GetTypeForAmount(-1) == PowerType.Debuff;
            Type? removalOwner = AccessTools.Method(power.GetType(), "AfterRemoved")?.DeclaringType;
            // Shrink's removal restores visuals only.
            customRemoval[i] = removalOwner != typeof(PowerModel)
                && removalOwner != typeof(MegaCrit.Sts2.Core.Models.Powers.ShrinkPower);
        }
        MikaelPowerRules.Add(rules, new CleanseRules(negative, customRemoval));
    }

    private static void DispatchForgottenSoul(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook == HotHookMask.ModifyCardPlayResultLocation && args.ActorSlot == 0
            && args.ResultPile == (byte)HotPileKind.Exhaust
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].Type != CardType.Status
            && (uint)args.CardIdx < (uint)s.TotalCardCount
            && (s.Cards[args.CardIdx].LocalKeywordsMask & HotCardKeywordMask.Exhaust) != 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.ForgottenSoulEntry is { } entry && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == entry)
            args.ResultPile = (byte)HotPileKind.Discard;
    }

    private static void AfterMikaelDamage(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, ref HotHookArgs args)
    {
        if (hook != HotHookMask.AfterDamageReceived || args.UnblockedDamage <= 0 || args.TargetSlot < 3
            || scratch.NeedsChoice || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.MikaelSlot < 0 || !HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot))
            return;

        byte target = args.TargetSlot;
        ref HotCreature enemy = ref HotCombatEngine.GetCreatureRef(ref s, target);
        ref HotRelicState trigger = ref s.RelicStates[effects.MikaelSlot + target - 3];
        int keySlot = effects.MikaelSlot + HotLimits.MaxEnemies;
        int targetId = unchecked((int)enemy.CombatId);
        int dealerId = HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            ? unchecked((int)HotCombatEngine.GetCreatureRef(ref s, args.ActorSlot).CombatId) : -1;
        HotRelicState cardKey = ToMikaelCardState(GetMikaelCardKey(in s, rules, in args));
        bool duplicate = s.RelicStates[keySlot].Current == targetId
            && s.RelicStates[keySlot].PreviousOrAux == enemy.CurrentHp
            && s.RelicStates[keySlot + 1].Current == args.UnblockedDamage
            && s.RelicStates[keySlot + 1].PreviousOrAux == dealerId
            && s.RelicStates[keySlot + 2].Current == cardKey.Current
            && s.RelicStates[keySlot + 2].PreviousOrAux == cardKey.PreviousOrAux;
        s.RelicStates[keySlot] = new HotRelicState { Current = targetId, PreviousOrAux = enemy.CurrentHp };
        s.RelicStates[keySlot + 1] = new HotRelicState { Current = args.UnblockedDamage, PreviousOrAux = dealerId };
        s.RelicStates[keySlot + 2] = cardKey;

        if (duplicate || enemy.CurrentHp <= 0 || enemy.CurrentHp * 2L >= enemy.MaxHp
            || trigger.Current >= effects.MikaelLimit)
            return;

        trigger.Current++;
        HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, target, Math.Max(1, enemy.MaxHp / 4));
        CleanseEnemy(ref s, rules, target);
    }

    private static void BeginMikaelCardPlay(ref CombatHotState s, HotRules rules, int playOffsetInPlay,
        int targetEnemySlot, out bool __state)
    {
        __state = CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.MikaelSlot >= 0;
        if (!__state)
            return;

        ushort uid = s.Cards[s.PlayStart + playOffsetInPlay].CardUid;
        long targetId = (uint)targetEnemySlot < (uint)s.EnemyCount
            ? s.Enemies[targetEnemySlot].Vital.CombatId : -1L;
        (_mikaelCardPlays ??= []).Add(new MikaelCardPlay(uid, 0, targetId));
    }

    private static void EndMikaelCardPlay(bool __state)
    {
        if (__state)
            _mikaelCardPlays!.RemoveAt(_mikaelCardPlays.Count - 1);
    }

    private static void CaptureMikaelCardPlay(HotRules rules, HotHookMask hook, ref HotHookArgs args)
    {
        if (hook != HotHookMask.BeforeCardPlayed || _mikaelCardPlays is not { Count: > 0 } plays
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) || effects.MikaelSlot < 0)
            return;

        // The play hook sees the UID even when the solver first assigned it after entering the play.
        plays[^1] = plays[^1] with { Uid = args.CardUid, PlayIndex = args.PlayIndex };
    }

    private static ulong GetMikaelCardKey(in CombatHotState s, HotRules rules, in HotHookArgs args)
    {
        if (args.CardDefId == 0)
            return 0;

        int playIndex = 0;
        long targetId = -1;
        if (args.CardUid != 0 && _mikaelCardPlays is { } plays)
        {
            for (int i = plays.Count - 1; i >= 0; i--)
            {
                if (plays[i].Uid != args.CardUid)
                    continue;
                playIndex = plays[i].PlayIndex;
                targetId = plays[i].TargetId;
                break;
            }
        }

        PileType pile = PileType.None;
        int pileIndex = -1;
        if ((uint)args.CardIdx < (uint)s.TotalCardCount)
        {
            HotPileKind hotPile = HotPiles.PileOfIndex(in s, args.CardIdx);
            pile = hotPile switch
            {
                HotPileKind.Hand => PileType.Hand,
                HotPileKind.Draw => PileType.Draw,
                HotPileKind.Discard => PileType.Discard,
                HotPileKind.Exhaust => PileType.Exhaust,
                HotPileKind.Play => PileType.Play,
                _ => throw Unsupported("Mikael's Blessing encountered an unknown card pile"),
            };
            pileIndex = args.CardIdx - HotPiles.ZoneStart(in s, hotPile);
        }

        return MikaelCardKey(rules.Cards[args.CardDefId].Entry, playIndex, targetId, pile, pileIndex);
    }

    private static ulong ParseMikaelCardKey(string key)
    {
        if (key == "none")
            return 0;

        string[] parts = key.Split(':');
        bool hasPile = parts[^1] != "none";
        int play = parts.Length - (hasPile ? 7 : 6);
        if (play < 3 || parts[play] != "play" || parts[play + 2] != "target" || parts[play + 4] != "pile"
            || !int.TryParse(parts[play + 1], out int playIndex)
            || !TryMikaelCombatId(parts[play + 3], out long targetId))
            throw Unsupported("Mikael's Blessing could not capture its last card play");

        PileType pile = PileType.None;
        int pileIndex = -1;
        if (hasPile
            && (!Enum.TryParse(parts[^2], out pile) || !int.TryParse(parts[^1], out pileIndex)))
            throw Unsupported("Mikael's Blessing could not capture its last card pile");

        return MikaelCardKey(parts[0], playIndex, targetId, pile, pileIndex);
    }

    private static bool TryMikaelCombatId(string value, out long id)
    {
        if (uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint combatId))
        {
            id = combatId;
            return true;
        }

        id = -1;
        return value == "none";
    }

    // Card ownership is constant in the supported single-player combat.
    private static ulong MikaelCardKey(string entry, int playIndex, long targetId, PileType pile, int pileIndex)
    {
        const ulong prime = 1099511628211;
        ulong hash = 14695981039346656037;
        foreach (char character in entry)
            hash = unchecked((hash ^ character) * prime);
        hash = unchecked((hash ^ (uint)playIndex) * prime);
        hash = unchecked((hash ^ (ulong)targetId) * prime);
        hash = unchecked((hash ^ (uint)pile) * prime);
        hash = unchecked((hash ^ (uint)pileIndex) * prime);
        return hash == 0 ? 1 : hash;
    }

    private static HotRelicState ToMikaelCardState(ulong key) => new()
    {
        Current = unchecked((int)key),
        PreviousOrAux = unchecked((int)(key >> 32)),
    };

    private static void CleanseEnemy(ref CombatHotState s, HotRules rules, byte target)
    {
        CleanseRules policy = MikaelPowerRules.GetValue(rules, _ => throw Unsupported("Mikael's Blessing lacks power rules"));
        for (int index = s.PowerCount - 1; index >= 0; index--)
        {
            HotPower power = s.Powers[index];
            if (power.OwnerSlot != target)
                continue;
            bool debuff = power.Amount < 0
                ? policy.NegativeDebuffs[power.PowerDefId]
                : rules.Powers[power.PowerDefId].Type == PowerType.Debuff;
            if (!debuff)
                continue;
            if (policy.CustomRemoval[power.PowerDefId])
                throw Unsupported($"Mikael's Blessing encountered a custom removal callback for {rules.Powers[power.PowerDefId].Entry}");
            HotCombatEngine.RemovePowerAt(ref s, index);
        }
        s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
    }

    private static void ResetMikaelOnSpawn(ref CombatHotState s, HotRules rules, byte newEnemySlot)
    {
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.MikaelSlot >= 0)
            s.RelicStates[effects.MikaelSlot + newEnemySlot] = default;
    }

    private static void ApplyKingOnBossRevival(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte slot, byte dealerSlot, HotMonsterId monsterId, string moveId)
    {
        // Native opening powers are already present in the live root and are
        // only re-applied by HextechRunes when Test Subject enters a new phase.
        if (monsterId != HotMonsterId.TestSubject || moveId != "RESPAWN_MOVE"
            || !(rules.IsBossEncounter || rules.IsEliteEncounter)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.KingSustainPercent == 0m)
            return;

        int sustain = Math.Max(1, (int)decimal.Floor(s.Enemies[slot].Vital.MaxHp * effects.KingSustainPercent));
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, dealerSlot, 0xFF, HotPowerId.ArtifactPower, 3);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, dealerSlot, 0xFF, HotPowerId.PlatingPower, sustain);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, dealerSlot, 0xFF, HotPowerId.RegenPower, sustain);
    }
}
