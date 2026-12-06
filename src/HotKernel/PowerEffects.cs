using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record PowerEffects(string? BurnEntry = null, int BurnStacks = 0, int GoldPerDamage = 0,
        ushort BurnDefId = 0, ushort SlowDefId = 0, ushort TemporarySlowDefId = 0, int FrostSlot = -1,
        int VeilStacks = 0, int[]? DragonFruitHp = null, decimal BurnGoldMultiplier = 1m,
        int FinalFormTier = 0, int FinalFormSlot = -1, ushort PlatingDefId = 0,
        int CerberusVigor = 0, ushort VigorDefId = 0, int InkletStacks = 0, ushort SlipperyDefId = 0,
        decimal[]? BoneGuardMultipliers = null, CantTouchThisEffect? CantTouchThis = null,
        int GripThreshold = 0, int GripSlot = -1, CorruptedBranchEffect? CorruptedBranch = null,
        EnemyFanEffect? EnemyFan = null, string? UltimateRefreshEntry = null,
        int HungerLimit = 0, int HungerCount = 0, int HungerSlot = -1,
        string? CoreOverloadEntry = null, int CoreOverloadFocus = 0,
        int MatriarchInterval = 0, bool MatriarchConsumed = false, int MatriarchSlot = -1,
        ArchmageEffect? Archmage = null, bool DivineConsumed = false, int DivineSlot = -1,
        HotOrbId[]? VoltaicHistory = null, int VoltaicSlot = -1,
        int EnemyDamageSlot = -1, ushort BloodPactDefId = 0,
        TarotClothEffect? TarotCloth = null, ushort EnemyBufferDefId = 0,
        bool TrickMagic = false, string? TrickMagicEntry = null, ushort AttackReplayDefId = 0, ushort TrickBufferDefId = 0);

    private sealed record CantTouchThisEffect(string Entry, decimal MinCost, int Buffer, ushort BufferDefId = 0);
    private sealed record TarotClothEffect(string Entry, int Replays, HashSet<string> Cards);

    [ThreadStatic] private static bool _resolvingBurn;

    private static void InstallPowerEffects(Harmony harmony)
    {
        Patch(harmony, typeof(HotCombatEngine), "DispatchSinglePowerHook", prefix: nameof(DispatchCompatPower));
        // The small DispatchHooks wrapper is inlined at some call sites.
        Patch(harmony, typeof(HotCombatEngine), "DispatchHooksCore",
            prefix: nameof(RecordVoltaicChannel), postfix: nameof(DispatchPowerEffects));
        Patch(harmony, typeof(HotRegentNecro), nameof(HotRegentNecro.SummonOsty), postfix: nameof(ApplyBoneGuard));
        Patch(harmony, typeof(HotMonsters), "ResolveReviveMove", postfix: nameof(ReapplyInkletAfterRevive));
        Patch(harmony, typeof(HotMonsters), "PurgeReclaimedEnemySlotState", postfix: nameof(ClearReclaimedFinalFormProc));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ExecuteCardEffects), prefix: nameof(ExecuteCompatCardEffects));
    }

    private static void AddPowerEffectRules(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        var capture = _capture!;
        PowerEffects powers = capture.Effects.Powers;
        if (powers.TrickMagic)
            powers = AddTrickMagicRules(ctx, powers);
        if (powers.TarotCloth is { } tarot)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == tarot.Entry);
            if (index < 0)
                throw Unsupported("Tarot Cloth definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, tarot.Entry, HotHookMask.ModifyCardPlayCount, false);
        }
        if ((capture.Effects.Enemy & EnemyEffects.CantTouchThis) != 0)
        {
            if (activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Enemy Can't Touch This requires a solver hook slot");
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_ENEMY_CANT_TOUCH_THIS", HotHookMask.AfterDamageGiven, false));
            activeRelics.Add(new HotActiveRelic(id, byte.MaxValue));
            activeRelicDefIds.Add(id);
            powers = powers with { EnemyBufferDefId = ctx.EnsurePowerDef(ModelDb.Power<BufferPower>()) };
        }
        if (powers.VoltaicHistory is { } history)
            powers = powers with { VoltaicSlot = AddVoltaicHistory(ctx, ref hot, activeRelics, activeRelicDefIds, history) };
        if ((capture.Effects.Enemy & (EnemyEffects.BloodPact | EnemyEffects.EscapePlan)) != 0)
            powers = AddEnemyDamageState(ctx, ref hot, activeRelics, activeRelicDefIds, capture, powers);
        if (powers.Archmage is { } archmage)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_ARCHMAGE", HotHookMask.AfterCardPlayed, archmage.Ordinal);
            powers = powers with { Archmage = archmage with { Slot = slot } };
        }
        if ((capture.Effects.Enemy & EnemyEffects.DivineIntervention) != 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<IntangiblePower>());
            powers = powers with { DivineSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_DIVINE_INTERVENTION", HotHookMask.BeforeSideTurnStart, powers.DivineConsumed ? 1 : 0) };
        }
        if (powers.CoreOverloadEntry is { } core)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == core);
            if (index < 0)
                throw Unsupported("Core Overload definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, core, HotHookMask.AfterOrbEvoked, false);
            ctx.EnsurePowerDef(ModelDb.Power<FocusPower>());
        }
        if (powers.MatriarchInterval > 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Upgrade: Lagavulin Matriarch requires a solver state slot");
            byte slot = hot.RelicStateCount++;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_LAGAVULIN_MATRIARCH", HotHookMask.BeforeSideTurnStart, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);
            hot.RelicStates[slot].Current = powers.MatriarchConsumed ? 1 : 0;
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
            ctx.EnsurePowerDef(ModelDb.Power<DexterityPower>());
            powers = powers with { MatriarchSlot = slot };
        }
        if (powers.UltimateRefreshEntry is { } refresh)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == refresh);
            if (index < 0)
                throw Unsupported("Ultimate Refresh definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, refresh, HotHookMask.ModifyCardPlayCount, false);
        }
        if (powers.HungerLimit > 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("I Hunger requires a solver state slot");
            byte slot = hot.RelicStateCount++;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_I_HUNGER",
                HotHookMask.ModifyCardPlayResultLocation | HotHookMask.AfterCardPlayed, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);
            hot.RelicStates[slot].Current = powers.HungerCount;
            powers = powers with { HungerSlot = slot };
        }
        if (powers.EnemyFan is { } fan)
            AddEnemyFanState(ref hot, ctx, activeRelics, activeRelicDefIds, fan);
        if (powers.CorruptedBranch is { } branch)
            AddCorruptedBranchRules(ctx, branch);
        if (powers.GripThreshold > 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("I Grip requires a solver state slot");
            byte slot = hot.RelicStateCount++;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_I_GRIP", HotHookMask.AfterCardPlayed, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);
            var modifier = capture.Modifier!;
            ulong playerId = modifier.ActiveRunState!.Players[0].NetId;
            hot.RelicStates[slot].Current = modifier.CombatTracking.GripPlayerCardsPlayedThisCombat.GetValueOrDefault(playerId);
            powers = powers with { GripSlot = slot };
        }
        if (powers.BurnEntry is { } entry)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == entry);
            if (index < 0)
                throw Unsupported("Burning Interest definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry,
                HotHookMask.AfterDamageGiven | HotHookMask.AfterDamageReceived, false);
            ushort id = ctx.EnsurePowerDef(ModelDb.Power<HextechBurnPower>());
            var def = ctx.Powers[id];
            ctx.Powers[id] = new HotPowerDef
            {
                DefId = id, Entry = def.Entry, Type = def.Type, StackType = def.StackType,
                HookMask = HotHookMask.AfterSideTurnStart | HotHookMask.BeforeTurnEnd,
                CanHealPlayer = false, HasRelevantTurnStartAmount = false, HasRelevantSkipDurationTick = false,
                SetupWeight = 0, OrderedVarNames = def.OrderedVarNames, DefaultVarValues = def.DefaultVarValues,
            };
            powers = powers with { BurnDefId = id };
        }

        if ((capture.Effects.Enemy & EnemyEffects.FrostWraith) != 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Frost Wraith requires a solver state slot");
            byte slot = hot.RelicStateCount++;
            hot.RelicStates[slot].Current = hot.RoundNumber;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_FROST_WRAITH", HotHookMask.BeforeSideTurnStart, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);
            powers = powers with
            {
                SlowDefId = ctx.EnsurePowerDef(ModelDb.Power<HextechPlayerSlowPower>()),
                TemporarySlowDefId = ctx.EnsurePowerDef(ModelDb.Power<HextechTemporarySlowPower>()),
                FrostSlot = slot,
            };
        }
        if ((capture.Effects.Enemy & EnemyEffects.FinalForm) != 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Final Form requires a solver state slot");

            byte slot = hot.RelicStateCount++;
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_FINAL_FORM",
                HotHookMask.BeforeSideTurnStart | HotHookMask.AfterDamageGiven, true));
            activeRelics.Add(new HotActiveRelic(id, slot));
            activeRelicDefIds.Add(id);

            var triggered = capture.Modifier!.CombatTracking.FinalFormTriggeredThisTurn;
            for (int i = 0; i < hot.EnemyCount; i++)
                if (triggered.Contains(hot.Enemies[i].Vital.CombatId))
                    hot.RelicStates[slot].Current |= 1 << i;
            powers = powers with { FinalFormSlot = slot, PlatingDefId = ctx.EnsurePowerDef(ModelDb.Power<PlatingPower>()) };
        }

        if (powers.CerberusVigor > 0)
        {
            if (activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Cerberus requires a solver hook slot");
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_CERBERUS", HotHookMask.BeforeSideTurnStart, false));
            activeRelics.Add(new HotActiveRelic(id, byte.MaxValue));
            activeRelicDefIds.Add(id);
            powers = powers with { VigorDefId = ctx.EnsurePowerDef(ModelDb.Power<VigorPower>()) };
        }

        if (powers.InkletStacks > 0)
            powers = powers with { SlipperyDefId = ctx.EnsurePowerDef(ModelDb.Power<SlipperyPower>()) };

        if (powers.CantTouchThis is { } buffer)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == buffer.Entry);
            if (index < 0)
                throw Unsupported("Can't Touch This definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, buffer.Entry, HotHookMask.AfterCardPlayed, false);
            powers = powers with { CantTouchThis = buffer with
                { BufferDefId = ctx.EnsurePowerDef(ModelDb.Power<BufferPower>()) } };
        }

        _capture = capture with { Effects = capture.Effects with { Powers = powers } };
    }

    private static void DispatchPowerEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, ref HotHookArgs args, byte phaseMask)
    {
        if (phaseMask != 3
            || hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.AfterDamageGiven or HotHookMask.AfterDamageReceived)
            || scratch.NeedsChoice || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        PowerEffects powers = effects.Powers;
        if (powers.EnemyDamageSlot >= 0)
            DispatchEnemyDamageEffects(ref s, ref cold, rules, scratch, hook, in args, effects);
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side != HotCombatSide.Player)
                return;
            if (powers.FinalFormSlot >= 0)
                s.RelicStates[powers.FinalFormSlot].Current = 0;
            if (powers.FrostSlot >= 0)
                AdvanceFrostWraith(ref s, ref cold, rules, scratch, powers);
            if (powers.VigorDefId != 0)
                ApplyCerberus(ref s, ref cold, rules, scratch, powers);
            if (powers.DivineSlot >= 0 && !scratch.NeedsChoice
                && s.RelicStates[powers.DivineSlot].Current == 0 && HextechRoundInterval.IsDue(s.RoundNumber, 4))
            {
                s.RelicStates[powers.DivineSlot].Current = 1;
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                {
                    byte enemy = s.ActiveEnemyRoster[i];
                    if ((s.Enemies[enemy].Vital.Flags & HotCreatureFlags.Alive) != 0)
                        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, (byte)(3 + enemy),
                            0xFF, HotPowerId.IntangiblePower, 1);
                }
            }
            if (powers.MatriarchSlot >= 0 && !scratch.NeedsChoice && s.Player.CurrentHp > 0
                && s.RelicStates[powers.MatriarchSlot].Current == 0
                && HextechRoundInterval.IsDue(s.RoundNumber, powers.MatriarchInterval))
            {
                s.RelicStates[powers.MatriarchSlot].Current = 1;
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF, HotPowerId.StrengthPower, -1);
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF, HotPowerId.DexterityPower, -1);
            }
            return;
        }

        if (hook == HotHookMask.AfterDamageGiven && powers.FinalFormSlot >= 0)
            ApplyFinalForm(ref s, ref cold, rules, scratch, ref args, powers);
        if (hook == HotHookMask.AfterDamageGiven && powers.EnemyBufferDefId != 0 && !scratch.NeedsChoice
            && args.ActorSlot >= 3 && args.TargetSlot < 3 && args.UnblockedDamage > 0
            && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            && HotCombatEngine.GetCreatureRef(ref s, args.ActorSlot).CurrentHp > 0
            && HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp > 0)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.ActorSlot, args.ActorSlot,
                powers.EnemyBufferDefId, 1);

        if (powers.BurnDefId == 0 || args.TargetSlot < 3 || s.Player.CurrentHp <= 0
            || !HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot))
            return;

        if (hook == HotHookMask.AfterDamageReceived)
        {
            if (_resolvingBurn && args.Amount > 0
                && s.Enemies[args.TargetSlot - 3].Vital.MaxHp < 10_000_000
                && !rules.HasRelic(HotRelicId.Ectoplasm))
            {
                // The game applies every gold modifier before converting the payout to an integer.
                decimal payout = (decimal)args.Amount * powers.GoldPerDamage * powers.BurnGoldMultiplier;
                int gold = (int)payout;
                s.Gold += gold;
                s.LongTermResourceValue += gold;
                if (gold > 0 && powers.DragonFruitHp is { } bonuses)
                    foreach (int hp in bonuses)
                        HotCombatEngine.GainMaxHp(ref s, ref cold, rules, scratch, 0, hp);
            }
            return;
        }

        bool hasCard = args.CardDefId > 0 && args.CardDefId < rules.Cards.Length;
        bool ownedDamage = args.ActorSlot < 3 || hasCard;
        bool skillDamage = hasCard && rules.Cards[rules.Cards[args.CardDefId].CanonicalDefId].Type == CardType.Skill;
        if (ownedDamage && (args.IsPoweredAttack || skillDamage))
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, 0,
                powers.BurnDefId, powers.BurnStacks, isCardSource: hasCard);
    }

    private static int AddEnemyProcSlot(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, string entry, HotHookMask hook, int current)
    {
        if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
            throw Unsupported($"{entry} requires a solver state slot");
        byte slot = hot.RelicStateCount++;
        ushort id = checked((ushort)ctx.Relics.Count);
        ctx.Relics.Add(CreateBridgeRelic(id, entry, hook, true));
        activeRelics.Add(new HotActiveRelic(id, slot));
        activeRelicDefIds.Add(id);
        hot.RelicStates[slot].Current = current;
        return slot;
    }

    private static void ApplyBoneGuard(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int amount)
    {
        if (amount <= 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.BoneGuardMultipliers is not { Length: > 0 } multipliers)
            return;

        foreach (decimal multiplier in multipliers)
        {
            int block = (int)Math.Floor(amount * multiplier);
            if (block > 0)
                HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, 0, block, isCardBlock: false);
            if (scratch.NeedsChoice)
                break;
        }
    }

    private static void ReapplyInkletAfterRevive(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte dealerSlot, HotMonsterId monsterId, string moveId)
    {
        // Test Subject reapplies combat-start hexes when it enters a new phase.
        if (monsterId == HotMonsterId.TestSubject && moveId == "RESPAWN_MOVE"
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.SlipperyDefId != 0)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, dealerSlot, 0xFF,
                effects.Powers.SlipperyDefId, effects.Powers.InkletStacks);
    }

    private static void ApplyCerberus(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, PowerEffects powers)
    {
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (s.Enemies[slot].Vital.CurrentHp > 0)
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, (byte)(slot + 3), 0xFF,
                    powers.VigorDefId, powers.CerberusVigor);
        }
    }

    private static void ApplyFinalForm(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, ref HotHookArgs args, PowerEffects powers)
    {
        int enemySlot = args.ActorSlot - 3;
        if ((uint)enemySlot >= s.EnemyCount || args.TargetSlot >= 3 || args.UnblockedDamage <= 0
            || HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp <= 0)
            return;

        ref HotRelicState tracking = ref s.RelicStates[powers.FinalFormSlot];
        int mask = 1 << enemySlot;
        ref HotCreature enemy = ref s.Enemies[enemySlot].Vital;
        if ((tracking.Current & mask) != 0 || enemy.CurrentHp <= 0)
            return;

        tracking.Current |= mask;
        int plating = FinalFormEnemyHex.ResolvePlating(enemy.MaxHp, powers.FinalFormTier);
        HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.ActorSlot, 0xFF, powers.PlatingDefId, plating);
    }

    private static void ClearReclaimedFinalFormProc(ref CombatHotState s, HotRules rules, byte reclaimedSlot)
    {
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.Powers.FinalFormSlot >= 0)
            s.RelicStates[effects.Powers.FinalFormSlot].Current &= ~(1 << reclaimedSlot);
    }

    private static bool DispatchCompatPower(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, int powerIdx, HotPowerDef def, ref HotHookArgs args)
    {
        if (hook == HotHookMask.ModifyCardPlayCount
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? trickEffects)
            && def.DefId != 0 && def.DefId == trickEffects.Powers.AttackReplayDefId)
        {
            HotPower replay = s.Powers[powerIdx];
            if (args.ActorSlot == replay.OwnerSlot && replay.Amount > 0 && args.CardDefId != 0
                && args.CardDefId < rules.Cards.Length && rules.Cards[args.CardDefId].Type == CardType.Attack)
            {
                args.PlayCount = checked(args.PlayCount + replay.Amount);
                HotCombatEngine.RemovePowerAt(ref s, powerIdx);
                s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
            }
            return false;
        }
        if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Enemy
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? bloodEffects)
            && def.DefId == bloodEffects.Powers.BloodPactDefId && def.DefId != 0)
        {
            HotPower temporary = s.Powers[powerIdx];
            if (temporary.OwnerSlot >= 3 && ((args.EnemyParticipantMask & 0x8000_0000u) == 0
                || (args.EnemyParticipantMask & (1u << (temporary.OwnerSlot - 3))) != 0))
                HotCombatEngine.RetireTempStat(ref s, ref cold, rules, scratch, powerIdx,
                    temporary.OwnerSlot, HotPowerId.StrengthPower, -temporary.Amount);
            return false;
        }
        ResolveBurnPower(ref s, ref cold, rules, scratch, hook, powerIdx, def, ref args);
        return true;
    }

    private static void ResolveBurnPower(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, int powerIdx, HotPowerDef def, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.AfterSideTurnStart or HotHookMask.BeforeTurnEnd)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || def.DefId != effects.Powers.BurnDefId)
            return;
        HotPower power = s.Powers[powerIdx];
        byte owner = power.OwnerSlot;
        bool enemy = owner >= 3;
        if ((enemy ? hook != HotHookMask.AfterSideTurnStart || args.Side != HotCombatSide.Enemy
                   : hook != HotHookMask.BeforeTurnEnd || args.Side != HotCombatSide.Player)
            || power.Amount <= 0 || HotCombatEngine.GetCreatureRef(ref s, owner).CurrentHp <= 0)
            return;

        int damage = HextechBurnPower.CalculateHpLoss(HotCombatEngine.GetCreatureRef(ref s, owner).CurrentHp, power.Amount);
        bool wasResolving = _resolvingBurn;
        try
        {
            _resolvingBurn = true;
            HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0xFF, owner, damage,
                isPoweredAttack: false, isUnblockable: enemy);
        }
        finally
        {
            _resolvingBurn = wasResolving;
        }
        if (!scratch.NeedsChoice && HotCombatEngine.GetCreatureRef(ref s, owner).CurrentHp > 0)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, owner, 0xFF, def.DefId,
                -(int)Math.Ceiling(power.Amount / 10m));
    }

    private static void AdvanceFrostWraith(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, PowerEffects powers)
    {
        if (s.Player.CurrentHp <= 0 || s.RelicStates[powers.FrostSlot].Current == s.RoundNumber)
            return;
        s.RelicStates[powers.FrostSlot].Current = s.RoundNumber;

        bool due = HextechRoundInterval.IsDue(s.RoundNumber, FrostWraithEnemyHex.TurnsNeeded);
        for (byte slot = 0; slot < 3; slot++)
        {
            if (!HotCombatEngine.IsCreatureSlotValid(in s, slot)
                || HotCombatEngine.GetCreatureRef(ref s, slot).CurrentHp <= 0)
                continue;

            int temporary = HotCombatEngine.FindPowerIndex(in s, slot, powers.TemporarySlowDefId);
            if (temporary >= 0)
            {
                int expired = s.Powers[temporary].Amount;
                HotCombatEngine.RemovePowerAt(ref s, temporary);
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, slot, slot, powers.SlowDefId, -expired);
                s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
            }

            if (!due)
                continue;
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, slot, 0xFF,
                powers.SlowDefId, FrostWraithEnemyHex.TemporarySlowAmount);
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, slot, 0xFF,
                powers.TemporarySlowDefId, FrostWraithEnemyHex.TemporarySlowAmount);
        }
    }
}
