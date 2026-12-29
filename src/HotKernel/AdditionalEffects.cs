using System.Reflection;
using System.Reflection.Emit;
using System.Globalization;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string MindStateEntry = "HEXTECH_COMPAT_MIND_OVER_MATTER";
    [ThreadStatic] private static HashSet<byte>? _applyingShrinkRay;
    [ThreadStatic] private static int _effectivePlayEnergy;
    private delegate void UpgradeWithers(ref CombatHotState s, HotRules rules);
    private static readonly UpgradeWithers FakeUpgradeWithers =
        AccessTools.DeclaredMethod(typeof(HotMonsters), "FakeUpgradeAllWitherCards").CreateDelegate<UpgradeWithers>();
    private static readonly Action<HotCardDef, bool> SetStrikeTag =
        AccessTools.PropertySetter(typeof(HotCardDef), nameof(HotCardDef.IsStrikeTag))
            .CreateDelegate<Action<HotCardDef, bool>>();

    private static void InstallAdditionalEffects(Harmony harmony)
    {
        Patch(harmony, typeof(HotRootBuilder), "FinalizeRules", prefix: nameof(AddBranchState));
        InstallLivingFog(harmony);
        Patch(harmony, typeof(HotCombatEngine), "ResetPlayerTurnCounters", postfix: nameof(ResetMindDraw));
        Patch(harmony, typeof(HotCombatEngine), "RunNextPlayerTurnStart", prefix: nameof(ApplyCompensationTicks));
        InstallVampireCrawler(harmony);
        Type energyScope = typeof(EffectivePlayEnergyScope);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ResolveMovedCardInPlay"),
            prefix: new HarmonyMethod(energyScope, nameof(EffectivePlayEnergyScope.Capture)),
            finalizer: new HarmonyMethod(energyScope, nameof(EffectivePlayEnergyScope.Restore)));
        MethodInfo settle = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "SettleDamageTarget");
        harmony.Patch(settle, transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallCompensationDamageHook)));
        harmony.Patch(settle, transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(TrackSkittishFirstHit)));
        Patch(harmony, typeof(HotRelics), nameof(HotRelics.DispatchRelicHook), prefix: nameof(DispatchCompatRelics));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotRelics), "HandleAfterDamageReceived"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(SplitCentennialPuzzleDraws)));
        Patch(harmony, typeof(HotCombatEngine), "DispatchHooksCore", postfix: nameof(DispatchEnemyCardAndTurnEffects));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchHooks), postfix: nameof(ApplyCompatMaxEnergy));
        Patch(harmony, typeof(HotCombatEngine), "ComputeModifiedBlockDecimal", postfix: nameof(ModifyEnemyBlock));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.GainBlockInternal)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallProteinShakeBlockConversion)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotMonsters), "ApplyAfterCreatureAddedHooks"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InsertEnemyHexSpawnHooks)));

        MethodInfo heal = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "HealCreature" && method.GetParameters().Length == 6);
        harmony.Patch(heal, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ModifyEnemyHeal)));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ComputePostCombatRelicHeal),
            postfix: nameof(CapPostCombatGlassCannonHeal));

        MethodInfo draw = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "DrawCards" && method.GetParameters().Length == 8);
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(DeferSpinToWinDraw)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallMindDrawHook)));
    }

    private static void AddBranchState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        if (_capture is not { } capture)
            return;

        AddSoulAndEnemyBranchState(ctx, ref hot, activeRelics, activeRelicDefIds);
        AddPowerEffectRules(ctx, ref hot, activeRelics, activeRelicDefIds);
        DefineStrikeGrowth(ctx, ref hot, activeRelics, activeRelicDefIds);
        DefineSolidTimeGrowth(ctx, ref hot);
        if (capture.Effects.Powers.PlayerBlueCandleEntry is { } blueCandle)
            DefinePlayerBlueCandleMedkit(ctx, blueCandle);
        if (capture.Effects.Powers.PlayerEndlessRotationEntry is { } rotation)
            DefinePlayerEndlessRotation(ctx, rotation);
        if (capture.Effects.Powers.PlayerDevilsDance is { } dance)
            DefineDevilsDance(ctx, dance);
        if (capture.Effects.Powers.EarthAwakens is { } earth)
            DefineEarthAwakens(ctx, earth);
        if (capture.Effects.Powers.Overtone is { } overtone)
            DefineOvertone(ctx, overtone);
        if (capture.Effects.Powers.IcathiasFall is { } icathia)
            DefineIcathiasFall(ctx, icathia);
        if (capture.Effects.Powers.Witchcap is { } witchcap)
            DefineWitchcap(ctx, witchcap);
        if (capture.Effects.Powers.SacredTreasures is { } treasures)
            DefineSacredTreasures(ctx, treasures);
        capture = _capture!;
        if (capture.Effects.Powers.PartingShot is { Damage: { } arrowDamage } parting)
        {
            int slot = AddPartingShotState(ctx, ref hot, activeRelics, activeRelicDefIds, arrowDamage);
            _capture = capture = capture with { Effects = capture.Effects with
                { Powers = capture.Effects.Powers with { PartingShot = parting with { Slot = slot, Damage = null } } } };
        }

        foreach (StarsForgeEffect stars in capture.Effects.StarsForges)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == stars.Entry);
            if (index < 0)
                throw Unsupported("Stars Forger definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, stars.Entry, stars.Hook, false);
        }

        if (capture.Effects.SummonForthEntry is { } summonEntry)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == summonEntry);
            if (index < 0)
                throw Unsupported("Summon Forth definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, summonEntry, HotHookMask.BeforeHandDraw, false);
        }

        if (capture.Effects.BlockForge is { } forge)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == forge.Entry);
            if (index < 0)
                throw Unsupported("Block Forger definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, forge.Entry, HotHookMask.AfterPlayerTurnStartEarly, false);
        }

        if (capture.Effects.ExplosionArt is { } explosion)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == explosion.Entry);
            if (index < 0)
                throw Unsupported("Explosion Art definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, explosion.Entry, HotHookMask.BeforeHandDraw, false);
            ctx.EnsureCanonicalCardDef(ModelDb.Card<BigBang>());
        }

        HotHookMask enemyHooks = capture.Effects.Powers.MiserableFateDivisor > 0
            || capture.Effects.Powers.SingularityAI != null
            || capture.Effects.Powers.MountainBlockPercent > 0m || capture.Effects.Powers.EnemyDoomsday > 0
            ? HotHookMask.BeforeSideTurnStart : HotHookMask.None;
        if (capture.Effects.Powers.EnemyDuffsVintageThreshold > 0)
            enemyHooks |= HotHookMask.BeforeTurnEnd;
        if ((capture.Effects.Enemy & EnemyEffects.SomethingForNothing) != 0)
            enemyHooks |= HotHookMask.ModifyCardPlayResultLocation;
        if (capture.Effects.Powers.EnemyFeyMagic || capture.Effects.OmniDragonSoul is { Tier: > 0 }
            || (capture.Effects.Enemy & (EnemyEffects.Sturdy | EnemyEffects.HandOfBaron)) != 0)
            enemyHooks |= HotHookMask.BeforeSideTurnStart;
        if ((capture.Effects.Enemy & (EnemyEffects.MirrorReflection | EnemyEffects.CorruptHeart)) != 0
            || capture.Effects.Powers.EnemyAncientWineHeal > 0m || capture.Effects.Powers.EnemyMasterOfDuality
            || capture.Effects.Powers.EnemyApotheosis || capture.Effects.Powers.TanksShieldBlock > 0 || capture.Effects.Powers.EnemySolidTimeAmount > 0)
            enemyHooks |= HotHookMask.AfterCardPlayed;
        if ((capture.Effects.Enemy & EnemyEffects.EndlessRotation) != 0 || capture.Effects.Powers.AeonglassWithers != null
            || capture.Effects.Powers.SoulFyshBeckons > 0)
            enemyHooks |= HotHookMask.AfterShuffle;
        if (capture.Effects.Powers.SoulFyshBeckons > 0)
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Beckon>());
        if (capture.Effects.Powers.AeonglassWithers > 0)
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Wither>());
        if ((capture.Effects.Enemy & EnemyEffects.Goldrend) != 0 || capture.Effects.Powers.EnemyBloodthirstFraction > 0m
            || capture.Effects.Powers.EnemyVampirismFraction > 0m
            || capture.Effects.Powers.EnemyShrinkRay || capture.Effects.Powers.EnemyFirebrand
            || capture.Effects.Powers.EnemyOminousPact || capture.Effects.Powers.EnemyCorrosion)
            enemyHooks |= HotHookMask.AfterDamageGiven;
        if (capture.Effects.Powers.SingularityAI != null)
            EnsureEnemyStatusCards(ctx);
        if (capture.Effects.Powers.EnemyOverflowMultiplier > 1m)
            enemyHooks |= HotHookMask.ModifyMaxEnergy;
        if (capture.Effects.Powers.EnemyBadTaste)
            enemyHooks |= HotHookMask.AfterPowerAmountChanged;
        if (capture.Effects.Powers.EnemyLoopDrawReduction > 0)
            enemyHooks |= HotHookMask.ModifyHandDraw;
        if (enemyHooks != HotHookMask.None)
        {
            if (activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Enemy card and turn effects require a solver hook slot");
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_ENEMY_CARD_AND_TURN", enemyHooks, false));
            activeRelics.Add(new HotActiveRelic(id, byte.MaxValue));
            activeRelicDefIds.Add(id);
        }

        if (capture.Effects.DeviantCognition)
        {
            // The builder owns these definitions, including the card generation pools.
            // Set the tag before the solver freezes its rules and reachability data.
            foreach (HotCardDef card in ctx.Cards)
            {
                if (card.Type == CardType.Attack && !card.IsStrikeTag)
                    SetStrikeTag(card, true);
            }
        }

        if (capture.Effects.InfiniteLoop is { } loop)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == loop.Entry);
            if (index < 0)
                throw Unsupported("Infinite Loop definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, loop.Entry, HotHookMask.ModifyMaxEnergy, false);
        }

        if (capture.Effects.FanTheHammer is { } fan)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == fan.Entry);
            if (index < 0)
                throw Unsupported("Fan the Hammer definition could not be captured");
            int activeIndex = activeRelics.FindIndex(active => active.RelicDefId == ctx.Relics[index].DefId);
            if (activeIndex < 0)
                throw Unsupported("Fan the Hammer active state could not be captured");
            _capture = capture with { Effects = capture.Effects with
                { FanTheHammer = fan with { Slot = activeRelics[activeIndex].StateSlot } } };
            capture = _capture;
        }

        if (capture.Effects.TapDanceEntry is { } tapEntry)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == tapEntry);
            if (index < 0)
                throw Unsupported("Tap Dance definition could not be captured");
            ctx.Relics[index] = new HotRelicDef
            {
                DefId = (ushort)index,
                Entry = tapEntry,
                HookMask = HotHookMask.AfterCardPlayed,
                IsStateful = false,
                IsTracked = false,
                CanHealPlayer = false,
                CanGenerateUnknown = false,
            };
        }

        if (capture.Effects.MindCost != 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Mind Over Matter requires one free solver state slot");

            // The solver already packs, hashes and stamps these counters per branch.
            byte slot = hot.RelicStateCount++;
            var definition = new HotRelicDef
            {
                DefId = checked((ushort)ctx.Relics.Count), Entry = MindStateEntry,
                HookMask = HotHookMask.None, IsStateful = true, IsTracked = false,
                CanHealPlayer = false, CanGenerateUnknown = false,
            };
            ctx.Relics.Add(definition);
            activeRelics.Add(new HotActiveRelic(definition.DefId, slot));
            activeRelicDefIds.Add(definition.DefId);
            var modifier = capture.Modifier!;
            ulong playerId = modifier.ActiveRunState.Players[0].NetId;
            hot.RelicStates[slot] = new HotRelicState
            {
                Current = modifier.CombatTracking.MindOverMatterPlayersTriggeredThisTurn.Contains(playerId) ? 1 : 0,
            };
            _capture = capture with { Effects = capture.Effects with { MindSlot = slot } };
            capture = _capture;
        }

        if ((capture.Effects.Enemy & EnemyEffects.Compensation) != 0)
        {
            if (hot.RelicStateCount + HotLimits.MaxEnemies > HotLimits.MaxRelicStates
                || activeRelics.Count + HotLimits.MaxEnemies > byte.MaxValue)
                throw Unsupported("Enemy Compensation requires solver state slots");
            byte first = hot.RelicStateCount;
            for (int i = 0; i < HotLimits.MaxEnemies; i++)
            {
                byte slot = hot.RelicStateCount++;
                ushort defId = checked((ushort)ctx.Relics.Count);
                var definition = new HotRelicDef
                {
                    DefId = defId, Entry = "HEXTECH_COMPAT_COMPENSATION_" + i.ToString("D2", CultureInfo.InvariantCulture),
                    HookMask = HotHookMask.None, IsStateful = true, IsTracked = false,
                    CanHealPlayer = false, CanGenerateUnknown = false,
                };
                ctx.Relics.Add(definition);
                activeRelics.Add(new HotActiveRelic(defId, slot));
                activeRelicDefIds.Add(defId);
            }
            _capture = capture with { Effects = capture.Effects with { CompensationSlot = first } };
            string delayedDamageEntry = ModelDb.Power<HextechNextTurnDamagePower>().Id.Entry;
            for (int i = hot.PowerCount - 1; i >= 0; i--)
            {
                ref HotPower power = ref hot.Powers[i];
                if (power.PowerDefId >= ctx.Powers.Count || ctx.Powers[power.PowerDefId].Entry != delayedDamageEntry)
                    continue;
                if (power.OwnerSlot < 3)
                    throw Unsupported("Enemy Compensation found delayed damage on a non-enemy target");
                int stateSlot = first + power.OwnerSlot - 3;
                if (stateSlot >= hot.RelicStateCount)
                    throw Unsupported("Enemy Compensation delayed damage target could not be captured");
                hot.RelicStates[stateSlot].Current = (int)Math.Min(9999L,
                    (long)hot.RelicStates[stateSlot].Current + Math.Max(0, power.Amount));
                HotCombatEngine.RemovePowerAt(ref hot, i);
            }
        }
    }

    private static void ApplyCompatMaxEnergy(HotRules rules, HotHookMask hook, ref HotHookArgs args)
    {
        if (hook == HotHookMask.ModifyMaxEnergy && args.ActorSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            args.MaxEnergy = checked(args.MaxEnergy + (effects.InfiniteLoop?.Energy ?? 0)
                + (effects.Powers.EnemyOverflowMultiplier > 1m ? 1 : 0));
    }

    private static void DispatchCompatRelics(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        ApplyUniversalScope(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyPlayerDualWield(rules, hook, activeRelicIdx, ref args);
        if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player
            && s.Player.CurrentHp > 0 && !scratch.NeedsChoice && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? doubleExistenceEffects)
            && doubleExistenceEffects.Powers.DoubleExistenceEntry is { } doubleExistence
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == doubleExistence)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.EchoFormPower, 1);
        if (hook == HotHookMask.ModifyCardPlayResultLocation)
            ApplyBlueCandleResultPile(rules, activeRelicIdx, ref args);
        if (hook == HotHookMask.AfterCardPlayed)
            ApplySomethingFromNothing(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed)
            ApplyDevilsDanceAttack(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardDrawn)
            ApplyEarthAwakensDraw(ref s, ref cold, rules, scratch, activeRelicIdx);
        ApplyOvertone(ref s, rules, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterDamageReceived)
            ApplyIcathiasFall(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        ApplyWitchcap(ref s, rules, hook, activeRelicIdx, ref args);
        ApplySacredTreasures(ref s, rules, hook, activeRelicIdx, ref args);
        ApplyPlayerSpeedDemon(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyPlayerJeweledGauntlet(ref s, rules, hook, activeRelicIdx, ref args);
        if (hook == HotHookMask.AfterCardPlayed)
            ApplyVampireCrawler(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterShuffle && args.ActorSlot == 0)
        {
            ApplyPlayerEndlessRotation(ref s, ref cold, rules, activeRelicIdx);
            DischargeMyriadSwords(ref s, ref cold, rules, scratch, activeRelicIdx);
        }
        if (hook == HotHookMask.ModifyCardPlayCount)
        {
            ApplyThoughtOverwrite(in s, rules, activeRelicIdx, ref args);
            ApplyTriPrismReplay(ref s, rules, activeRelicIdx, ref args);
        }
        if (hook == HotHookMask.ModifyDamageAdditive)
            ApplyPactsEndDamageBonus(in s, rules, activeRelicIdx, ref args);
        if (hook == HotHookMask.BeforeHandDraw && args.ActorSlot == 0)
            ApplySendThemIn(ref s, ref cold, rules, scratch, activeRelicIdx);
        if (hook == HotHookMask.BeforeHandDraw)
            ApplyColorDiscovery(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        if (hook == HotHookMask.ModifyHandDraw)
            ApplyGiantSlayerDraw(rules, activeRelicIdx, ref args);
        if (hook == HotHookMask.AfterDamageGiven)
        {
            ApplyGiantSerpentsFang(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
            ApplyPlayerBloodthirst(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        }
        ApplyGrowingStronger(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && s.Player.CurrentHp > 0 && !scratch.NeedsChoice
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Brand
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? brandEffects)
            && brandEffects.Powers.BrandEntry is { } brand)
        {
            HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
            if (relic.StateSlot < s.RelicStateCount && rules.Relics[relic.RelicDefId].Entry == brand)
            {
                s.RelicStates[relic.StateSlot].Current++;
                if (brandEffects.Powers.BrandPercent > 0m)
                    s.Growth[BrandGrowthSlot]++;
            }
        }
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !scratch.NeedsChoice
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Bodyguard
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? bodyguardEffects)
            && bodyguardEffects.Powers.BodyguardUpgradeEntry is { } bodyguard
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == bodyguard)
            HotRegentNecro.HealOsty(ref s, ref cold, rules, scratch, s.Osty.MaxHp - s.Osty.CurrentHp);
        if (hook == HotHookMask.AfterPowerAmountChanged && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && args.PowerDefId > 0 && args.PowerDefId < rules.Powers.Length
            && rules.Powers[args.PowerDefId].PowerId == HotPowerId.DoomPower
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? tauntEffects)
            && tauntEffects.Powers.TauntEntry is { } taunt
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == taunt)
            HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, tauntEffects.Powers.TauntDraw, fromHandDraw: false);
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && s.Player.CurrentHp > 0 && !scratch.NeedsChoice
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Soul
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? soulEffects)
            && soulEffects.Powers.SoulUpgradeEntry is { } soulUpgrade
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == soulUpgrade)
            HotCombatEngine.GainEnergy(ref s, rules, soulEffects.Powers.SoulUpgradeEnergy);
        ApplyPlayerEightPennyGate(rules, hook, activeRelicIdx, ref args);
        ApplyUnbrokenSong(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed)
            ApplyArcanePunch(ref s, rules, activeRelicIdx, in args);
        ApplyAutomatonContract(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed)
            ApplyHunterContract(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        ApplyNecrobinderContract(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyOminousPact(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        TrackStrikeGrowth(ref s, rules, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed)
            TrackSolidTimeGrowth(ref s, rules, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && args.ActorSlot == 0
            && activeRelicIdx < rules.ActiveRelics.Length && s.Player.CurrentHp > 0 && s.RoundNumber > 0 && !scratch.NeedsChoice
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? strideEffects)
            && strideEffects.Powers.HittingStrideEntry is { } stride
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == stride)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.AimPower, s.RoundNumber);
        ApplyInfernalConduit(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyMyShiniesGold(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyDuffsVintage(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.BeforeHandDraw && args.ActorSlot == 0)
            ApplyPlayerSingularityAI(ref s, ref cold, rules, scratch, activeRelicIdx);
        ApplyPlayerMindOverMatter(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyBlankCheck(ref s, ref cold, rules, scratch, hook, activeRelicIdx, ref args);
        ApplyKingForger(ref s, ref cold, rules, scratch, hook, activeRelicIdx, ref args);
        ApplyBorrowedTimeUpgrade(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterDamageGiven && args.TargetSlot >= 3 && args.Amount > 0
            && (args.ActorSlot < 3 || args.CardDefId != 0)
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? goldrendEffects)
            && goldrendEffects.Powers.PlayerGoldrendEntry is { } goldrend
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == goldrend)
            GrantHextechGold(ref s, ref cold, rules, scratch, goldrendEffects.Powers.GoldrendPerHit, goldrendEffects.Powers);
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !scratch.NeedsChoice
            && s.Player.CurrentHp > 0 && args.CardDefId != 0 && (uint)args.CardIdx < s.TotalCardCount
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Cards[args.CardDefId] is { CardId: HotCustomCardId.Bash or HotCustomCardId.Break } bashCard
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? bashEffects)
            && bashEffects.Powers.BashUpgradeEntry is { } bash
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == bash)
        {
            int strength = HotRegentNecro.GetVarInt(in s.Cards[args.CardIdx], bashCard,
                "VulnerablePower", bashCard.GetMagic(s.Cards[args.CardIdx].UpgradeLevel));
            if (strength > 0)
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                    HotPowerId.StrengthPower, strength, isCardSource: true);
        }
        ApplyMisery(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && args.ActorSlot == 0
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? royaltiesEffects)
            && royaltiesEffects.Powers.RoyaltiesUpgradeEntry is { } royalties
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == royalties)
        {
            int amount = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.RoyaltiesPower);
            if (amount > 0)
                GrantHextechGold(ref s, ref cold, rules, scratch, amount, royaltiesEffects.Powers);
        }
        if (hook == HotHookMask.ModifyMaxEnergy && args.ActorSlot == 0
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? eurekaEffects)
            && eurekaEffects.Powers.EurekaEntry is { } eureka
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == eureka)
            args.MaxEnergy = checked(args.MaxEnergy + eurekaEffects.Powers.EurekaEnergy);

        if (hook == HotHookMask.ModifyHandDraw && args.ActorSlot == 0 && s.PlayerTurnNumber == 1
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? preparedEffects)
            && preparedEffects.Powers.PreparedForgeEntry is { } prepared
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == prepared)
            args.HandDrawCount = checked(args.HandDrawCount + preparedEffects.Powers.PreparedForgeDraw);

        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !scratch.NeedsChoice
            && s.Stars > 0 && args.CardDefId > 0 && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Venerate
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? venerateEffects)
            && venerateEffects.Powers.VenerateUpgradeEntry is { } venerate
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == venerate)
            HotCombatEngine.GainStars(ref s, ref cold, rules, scratch, s.Stars);

        if (hook == HotHookMask.AfterStarsSpent)
            ApplyUnsealedThroneOnSpend(ref s, rules, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && args.CardDefId > 0 && rules.Cards[args.CardDefId].Type == CardType.Attack
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? shieldEffects)
            && shieldEffects.Powers.PlayerTanksShieldEntry is { } shield
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == shield)
        {
            int cardIndex = HotCombatEngine.FindCardIndexByUidAnyPile(in s, args.CardUid);
            HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, 0,
                shieldEffects.Powers.PlayerTanksShieldBlock, isCardBlock: true,
                cardIndex, args.CardDefId, isUnpowered: true);
        }
        ApplyGalacticGift(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyRallyingCall(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyHeavenlyDrill(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        ApplyClawUpgrade(ref s, rules, hook, activeRelicIdx, in args);
        ApplyMadScientist(ref s, rules, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && args.ActorSlot == 0)
        {
            ApplyHappyAccident(ref s, ref cold, rules, scratch, activeRelicIdx);
            if (!scratch.NeedsChoice && s.Player.CurrentHp > 0 && (s.CombatFlags & HotCombatFlags.HasOsty) != 0
                && s.Osty.CurrentHp > 0 && activeRelicIdx < rules.ActiveRelics.Length
                && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? boneEffects)
                && boneEffects.Powers.ImmortalBoneEntry is { } bone
                && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == bone)
            {
                int heal = Math.Max(1, (int)decimal.Floor(s.Osty.MaxHp * boneEffects.Powers.ImmortalBoneHealFraction));
                HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, 1, heal);
            }
        }
        if (hook == HotHookMask.AfterOrbChanneled)
            ApplyOrbSymbiosis(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
        ApplyViolentChordUpgrade(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardGenerated)
            UpgradeManipulatedCard(ref s, ref cold, rules, activeRelicIdx, in args);
        if (hook == HotHookMask.AfterCardGenerated && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && (uint)args.CardIdx < (uint)s.TotalCardCount && args.CardDefId > 0
            && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Sadness
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? mixedEffects)
            && mixedEffects.Powers.MixedFeelingsEntry is { } mixedFeelings
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == mixedFeelings)
        {
            ushort joy = rules.GetCardDefId(HotCustomCardId.Joy);
            for (int i = 0; i < mixedEffects.Powers.MixedFeelingsJoyCount && !scratch.NeedsChoice; i++)
                HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, joy, HotPileKind.Hand);
        }
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !scratch.NeedsChoice
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].CardId == HotCustomCardId.Misery
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? miseryEffects)
            && miseryEffects.Powers.MiseryRuneEntry is { } misery
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == misery)
            DoubleMiseryDebuffs(ref s, ref cold, rules, scratch, args.TargetSlot);

        if (hook == HotHookMask.AfterPlayerTurnStartEarly && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? vigorEffects)
            && vigorEffects.Powers.VigorForgeEntry is { } vigor
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == vigor)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.VigorPower, vigorEffects.Powers.VigorForgeAmount);

        if (hook == HotHookMask.AfterDamageGiven && args.TargetSlot >= 3 && args.UnblockedDamage > 0
            && !scratch.NeedsChoice && activeRelicIdx < rules.ActiveRelics.Length
            && (args.ActorSlot < 3 || args.CardDefId > 0 && args.CardDefId < rules.Cards.Length)
            && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? rayEffects)
            && rayEffects.Powers.ShrinkRayEntry is { } ray
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == ray
            && (_applyingShrinkRay ??= []).Add(activeRelicIdx))
        {
            try
            {
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, 0,
                    HotPowerId.ShrinkPower, rayEffects.Powers.ShrinkRayAmount, isCardSource: args.CardDefId > 0);
            }
            finally
            {
                _applyingShrinkRay.Remove(activeRelicIdx);
            }
        }

        if (hook == HotHookMask.AfterDeath && args.TargetSlot >= 3 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? corpseEffects)
            && corpseEffects.Powers.CorpseExplosionEntry is { } corpse
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == corpse
            && HotMonsters.ShouldEnemyBeRemovedFromCombatAfterDeath(in s, rules, args.TargetSlot))
        {
            int poison = HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).MaxHp;
            Span<byte> enemies = stackalloc byte[HotLimits.MaxEnemies];
            int count = HotCombatEngine.SnapshotLivingEnemies(in s, enemies);
            for (int i = 0; i < count && !scratch.NeedsChoice; i++)
            {
                byte target = (byte)(3 + enemies[i]);
                if (target != args.TargetSlot)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, 0, HotPowerId.PoisonPower, poison);
            }
        }

        if (hook == HotHookMask.AfterPowerAmountChanged && args.ActorSlot == 0 && args.TargetSlot >= 3
            && args.Amount > 0 && s.Player.CurrentHp > 0 && !scratch.NeedsChoice
            && args.PowerDefId < rules.Powers.Length && rules.Powers[args.PowerDefId].PowerId == HotPowerId.VulnerablePower
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? glareEffects)
            && glareEffects.Powers.FuriousGlareEntry is { } glare
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == glare)
        {
            int strength = (int)decimal.Floor(args.Amount * glareEffects.Powers.FuriousGlareStrength);
            if (strength > 0)
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StrengthPower, strength);
        }
        if (hook is HotHookMask.ModifyDamageAdditive or HotHookMask.ModifyBlockAdditive
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? dualityEffects)
            && dualityEffects.Powers.MasterOfDualityEntry is { } duality
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == duality)
        {
            if (hook == HotHookMask.ModifyDamageAdditive && args.ActorSlot == 0 && args.IsPoweredAttack)
                args.DecimalValue += HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.DexterityPower);
            if (hook == HotHookMask.ModifyBlockAdditive && args.IsCardBlock
                && (args.CardDefId != 0 || args.CardIdx >= 0 || args.TargetSlot == 0))
                args.DecimalValue += HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.StrengthPower);
        }
        if (hook == HotHookMask.ModifyCardPlayCount && args.ActorSlot == 0 && args.CardDefId > 0
            && args.CardDefId < rules.Cards.Length && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? tarotEffects)
            && tarotEffects.Powers.TarotCloth is { } tarot
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == tarot.Entry
            && tarot.Cards.Contains(rules.Cards[rules.Cards[args.CardDefId].CanonicalDefId].Entry))
            args.PlayCount = checked(args.PlayCount + tarot.Replays);

        if (hook == HotHookMask.AfterOrbEvoked && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? coreEffects)
            && coreEffects.Powers.CoreOverloadEntry is { } core
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == core)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.FocusPower, coreEffects.Powers.CoreOverloadFocus);

        if (hook == HotHookMask.ModifyCardPlayCount && args.ActorSlot == 0 && _effectivePlayEnergy >= 2
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? refreshEffects)
            && refreshEffects.Powers.UltimateRefreshEntry is { } refresh
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == refresh)
            args.PlayCount++;

        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && args.ActorSlot == 0
            && activeRelicIdx < rules.ActiveRelics.Length && s.Player.CurrentHp > 0 && !scratch.NeedsChoice
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? precisionEffects)
            && precisionEffects.Powers.PrecisionEntry is { } precision
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == precision)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.FocusPower, precisionEffects.Powers.PrecisionFocus);

        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && args.ActorSlot == 0
            && activeRelicIdx < rules.ActiveRelics.Length && s.Player.CurrentHp > 0 && !scratch.NeedsChoice
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? summonForgeEffects))
        {
            string entry = rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry;
            if (summonForgeEffects.Powers.SummonForge is { } summon && entry == summon.Entry)
                HotRegentNecro.SummonOsty(ref s, ref cold, rules, scratch, summon.Amount);
            else if (s.PlayerTurnNumber == 1 && summonForgeEffects.Powers.NecrobinderForge is { } openingSummon
                && entry == openingSummon.Entry)
                HotRegentNecro.SummonOsty(ref s, ref cold, rules, scratch, openingSummon.Amount);
        }

        if (hook is HotHookMask.AfterBlockGained or HotHookMask.AfterHeal)
            DispatchCircleOfDeath(ref s, ref cold, rules, scratch, hook, activeRelicIdx, in args);

        if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player)
        {
            if (!scratch.NeedsChoice && s.Player.CurrentHp > 0 && activeRelicIdx < rules.ActiveRelics.Length
                && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? heldShotEffects)
                && heldShotEffects.Powers.HeldShotEntry is { } heldShot
                && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == heldShot)
            {
                int block = checked(HotFoolTarot.CountAvailableArrows(in s) * heldShotEffects.Powers.HeldShotBlock);
                if (block > 0)
                    HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, 0, block, isCardBlock: false);
            }
            if (!scratch.NeedsChoice && s.Player.CurrentHp > 0 && s.Player.Block > 0
                && activeRelicIdx < rules.ActiveRelics.Length
                && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? groundedEffects)
                && groundedEffects.Powers.GroundedEntry is { } grounded
                && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == grounded)
                HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, 0, s.Player.Block,
                    isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
            ApplyScaredStiff(ref s, ref cold, rules, scratch, activeRelicIdx);
        }
        if (hook == HotHookMask.AfterCardExhausted)
        {
            DispatchCorruptedBranch(ref s, ref cold, rules, scratch, activeRelicIdx, ref args);
            ApplyLifeFlow(ref s, ref cold, rules, scratch, activeRelicIdx, in args);
            ApplyRekindle(ref s, rules, scratch, activeRelicIdx, in args);
        }

        // AfterCardPlayed carries the effective energy value, including X and auto-play.
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !scratch.NeedsChoice
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? bufferEffects)
            && bufferEffects.Powers.CantTouchThis is { Buffer: > 0 } buffer
            && args.EnergySpent >= buffer.MinCost
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == buffer.Entry)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, 0, 0, buffer.BufferDefId, buffer.Buffer);

        if (hook is HotHookMask.AfterPlayerTurnStartEarly or HotHookMask.AfterSideTurnStart
            && args.Side == HotCombatSide.Player && s.Player.CurrentHp > 0
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? starsEffects))
        {
            string entry = rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry;
            foreach (StarsForgeEffect stars in starsEffects.StarsForges)
            {
                if (stars.Entry == entry && stars.Hook == hook
                    && (hook != HotHookMask.AfterSideTurnStart || s.PlayerTurnNumber == 1))
                    HotCombatEngine.GainStars(ref s, ref cold, rules, scratch, stars.Stars);
            }
        }

        if (hook == HotHookMask.BeforeHandDraw && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? summonEffects)
            && summonEffects.SummonForthEntry is { } summonEntry
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == summonEntry)
        {
            Span<ushort> blades = stackalloc ushort[HotLimits.MaxCards];
            int count = 0;
            // Snapshot Draw, Discard and Exhaust before any moves change their order.
            for (int i = s.DrawStart; i < s.PlayStart; i++)
                if (rules.Cards[s.Cards[i].CardDefId].CardId == HotCustomCardId.SovereignBlade)
                    blades[count++] = HotCombatEngine.EnsureCardUid(ref s, i);

            foreach (ushort uid in blades[..count])
            {
                int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
                HotCombatEngine.MoveCardToHandOrDiscard(ref s, index);
            }
        }

        if (hook == HotHookMask.AfterPlayerTurnStartEarly && args.ActorSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? startEffects)
            && startEffects.BlockForge is { Block: > 0 } forge
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == forge.Entry)
        {
            HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, 0, forge.Block,
                isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
        }

        if (hook == HotHookMask.BeforeHandDraw && args.ActorSlot == 0 && s.Player.CurrentHp > 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? drawEffects)
            && drawEffects.ExplosionArt is { } explosion
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == explosion.Entry)
        {
            ushort bigBang = rules.GetCardDefId(HotCustomCardId.BigBang);
            for (int i = 0; i < explosion.Cards && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
                HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, bigBang, HotPileKind.Hand);
        }

        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? fanEffects)
            && fanEffects.FanTheHammer is { Slot: >= 0 } fan
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.ActiveRelics[activeRelicIdx].StateSlot == fan.Slot
            && fan.Slot < s.RelicStateCount)
        {
            ref HotRelicState fanState = ref s.RelicStates[fan.Slot];
            if (hook == HotHookMask.ModifyCardPlayCount && args.ActorSlot == 0
                && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
                && rules.Cards[args.CardDefId].Type == CardType.Attack && fanState.Current == 0)
            {
                fanState.Current = 1;
                fanState.PreviousOrAux = args.CardUid;
                args.PlayCount = checked(args.PlayCount + fan.Replays);
            }
            else if (hook == HotHookMask.AfterCardPlayed && fanState.PreviousOrAux != 0
                && fanState.PreviousOrAux == args.CardUid && args.PlayIndex >= args.PlayCount - 1)
            {
                fanState.PreviousOrAux = 0;
            }
        }

        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].Type == CardType.Attack
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.TapDanceEntry is { } tapEntry
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == tapEntry)
        {
            HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, 1, fromHandDraw: false);
        }
    }

    private static IEnumerable<CodeInstruction> InstallMindDrawHook(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        MethodInfo slitherCost = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CostSetThisCombat");
        int anchor = code.FindLastIndex(instruction => instruction.Calls(slitherCost));
        int next = anchor + 1;
        // Verified against the pinned 1.0.9 DLL. Local 7 holds the drawn card UID.
        // The shared join point after intrinsic draw effects increments the draw count.
        if (anchor < 0 || next + 3 >= code.Count || code[next].opcode != OpCodes.Ldloc_3
            || code[next + 1].opcode != OpCodes.Ldc_I4_1 || code[next + 2].opcode != OpCodes.Add
            || code[next + 3].opcode != OpCodes.Stloc_3)
            throw new InvalidOperationException("Could not locate the solver's post-draw hook.");

        var first = new CodeInstruction(OpCodes.Ldarg_0);
        first.labels.AddRange(code[next].labels);
        code[next].labels.Clear();
        code.InsertRange(next,
        [
            first, new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldloc_S, (byte)7),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ApplyMindDraw))),
        ]);
        return code;
    }

    private static IEnumerable<CodeInstruction> InstallCompensationDamageHook(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        MethodInfo preview = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "PreviewUnblockedDamage");
        Type sourceType = typeof(HotCombatEngine).GetNestedType("HotDamageSource", BindingFlags.NonPublic)
            ?? throw new MissingMemberException(typeof(HotCombatEngine).FullName, "HotDamageSource");
        MethodInfo capOnly = AccessTools.PropertyGetter(sourceType, "CapOnlyModifiers")
            ?? throw new MissingMethodException(sourceType.FullName, "get_CapOnlyModifiers");
        int call = code.FindLastIndex(instruction => instruction.Calls(preview));
        if (call < 0 || call + 1 >= code.Count || !TryGetStoredLocal(code[call + 1], out LocalBuilder? local))
            throw new InvalidOperationException("Could not locate the post-block damage amount for Compensation.");
        int insert = call + 2;
        var first = new CodeInstruction(OpCodes.Ldarg_0);
        code.InsertRange(insert,
        [
            first, new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_S, (byte)5), new(OpCodes.Ldarg_S, (byte)4),
            new(OpCodes.Call, capOnly), new(OpCodes.Ldloca, local),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(SplitCompensationDamage))),
        ]);
        return code;
    }

    private static bool TryGetStoredLocal(CodeInstruction instruction, out LocalBuilder? local)
    {
        local = instruction.operand as LocalBuilder;
        return (instruction.opcode == OpCodes.Stloc_S || instruction.opcode == OpCodes.Stloc) && local is not null;
    }

    [ThreadStatic] private static bool _resolvingCompensationTick;

    private static void SplitCompensationDamage(ref CombatHotState s, HotRules rules, byte targetSlot,
        bool capOnlyModifiers, ref decimal amount)
    {
        if (capOnlyModifiers || _resolvingCompensationTick || amount <= 0m || targetSlot < 3
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.CompensationSlot < 0)
            return;
        int stateSlot = effects.CompensationSlot + targetSlot - 3;
        if ((uint)stateSlot >= s.RelicStateCount)
            return;
        int deferred = (int)Math.Min(decimal.Floor(amount / 2m), 9999m);
        if (deferred <= 0)
            return;
        amount -= deferred;
        if (amount < HotCombatEngine.GetCreatureRef(ref s, targetSlot).CurrentHp)
            s.RelicStates[stateSlot].Current = (int)Math.Min(9999L, (long)s.RelicStates[stateSlot].Current + deferred);
        else
            s.RelicStates[stateSlot].Current = 0;
    }

    private static void ApplyCompensationTicks(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, bool takingExtraTurn)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;
        if (!takingExtraTurn && effects.Powers.MatriarchSlot >= 0)
            s.RelicStates[effects.Powers.MatriarchSlot].Current = 0;
        if (!takingExtraTurn && effects.Powers.VineShamblerSlot >= 0)
            s.RelicStates[effects.Powers.VineShamblerSlot].Current = 0;
        if (!takingExtraTurn && effects.Powers.LeafSlimeSlot >= 0)
            s.RelicStates[effects.Powers.LeafSlimeSlot].Current = 0;
        if (!takingExtraTurn && effects.Powers.DivineSlot >= 0)
            s.RelicStates[effects.Powers.DivineSlot].Current = 0;
        if (!takingExtraTurn && effects.Powers.QueenSlot >= 0)
            s.RelicStates[effects.Powers.QueenSlot].Current = 0;
        if (effects.CompensationSlot < 0)
            return;
        try
        {
            _resolvingCompensationTick = true;
            int count = Math.Min((int)s.EnemyCount, HotLimits.MaxEnemies);
            for (int i = 0; i < count; i++)
            {
                int stateSlot = effects.CompensationSlot + i;
                if (stateSlot >= s.RelicStateCount)
                    break;
                int damage = s.RelicStates[stateSlot].Current;
                s.RelicStates[stateSlot].Current = 0;
                if (damage > 0 && HotCombatEngine.IsCreatureSlotValid(in s, (byte)(3 + i)))
                    HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0xFF, (byte)(3 + i),
                        damage, isPoweredAttack: false, isUnblockable: true);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return;
            }
        }
        finally
        {
            _resolvingCompensationTick = false;
        }
    }

    private static void ApplyMindDraw(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, ushort uid)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.MindSlot < 0 || s.Player.CurrentHp <= 0 || s.RelicStates[effects.MindSlot].Current != 0)
            return;

        // The first draw consumes the trigger even when the card costs X.
        s.RelicStates[effects.MindSlot].Current = 1;
        int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
        if (index >= 0 && (s.Cards[index].Flags & HotCardFlags.CostsX) == 0)
        {
            HotCostModifiers.AddEnergyModifierExact(ref s.Cards[index], ref cold, (short)effects.MindCost,
                isAbsolute: false,
                expiration: (int)(LocalCostModifierExpiration.EndOfTurn | LocalCostModifierExpiration.WhenPlayed),
                isReduceOnly: false);
        }
    }

    private static void ResetMindDraw(ref CombatHotState s, HotRules rules)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;
        if (effects.MindSlot >= 0)
            s.RelicStates[effects.MindSlot].Current = 0;
        if (effects.Powers.TriPrism?.Slots is { } prismSlots)
            foreach (byte slot in prismSlots)
                s.RelicStates[slot].Current = 0;
        if (effects.Powers.LivingFogSlot >= 0)
            s.RelicStates[effects.Powers.LivingFogSlot].Current = 0;
        if (effects.Powers.InspectSlot >= 0)
            s.RelicStates[effects.Powers.InspectSlot].Current = 0;
        if (effects.Powers.HungerSlot >= 0)
            s.RelicStates[effects.Powers.HungerSlot].Current = 0;
        if (effects.FanTheHammer is { Slot: >= 0 } fan && fan.Slot < s.RelicStateCount)
            s.RelicStates[fan.Slot] = default;
    }

    private static void DispatchEnemyCardAndTurnEffects(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, ref HotHookArgs args, byte phaseMask)
    {
        if (phaseMask != 3 || scratch.NeedsChoice
            || hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.ModifyCardPlayResultLocation or HotHookMask.AfterCardPlayed or HotHookMask.ShouldDraw or HotHookMask.AfterCardExhausted or HotHookMask.AfterShuffle or HotHookMask.AfterCardDrawn or HotHookMask.BeforeCardPlayed or HotHookMask.ModifyHandDraw)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        if (hook == HotHookMask.ModifyHandDraw)
        {
            if (args.ActorSlot == 0 && effects.Powers.EnemyLoopDrawReduction > 0)
                args.HandDrawCount = Math.Max(0, args.HandDrawCount - effects.Powers.EnemyLoopDrawReduction);
            return;
        }

        if (hook == HotHookMask.BeforeCardPlayed)
        {
            if (effects.Powers.LivingFogSlot >= 0 && args.ActorSlot == 0 && args.PlayIndex == 0
                && args.CardDefId > 0 && rules.Cards[args.CardDefId].Type == CardType.Skill)
            {
                ref int skills = ref s.RelicStates[effects.Powers.LivingFogSlot].Current;
                if (skills < LivingFogEnemyHex.SkillLimit)
                    skills++;
            }
            return;
        }

        if (hook == HotHookMask.AfterCardDrawn)
        {
            if (args.ActorSlot == 0 && effects.Powers.EnemySwiftSlot >= 0)
                ApplyEnemyDrawProgress(ref s, ref cold, rules, scratch, effects.Powers.EnemySwiftSlot,
                    effects.Powers.EnemySwiftThreshold, HotPowerId.ArtifactPower);
            if (args.ActorSlot == 0 && effects.Powers.WarmogsSlot >= 0)
                ApplyEnemyDrawProgress(ref s, ref cold, rules, scratch, effects.Powers.WarmogsSlot,
                    effects.Powers.WarmogsThreshold, HotPowerId.PlatingPower);
            if (args.ActorSlot == 0 && effects.Powers.NightstalkingSlot >= 0)
                ApplyEnemyDrawProgress(ref s, ref cold, rules, scratch, effects.Powers.NightstalkingSlot,
                    NightstalkingEnemyHex.CardsPerSlippery, HotPowerId.SlipperyPower);
            return;
        }

        if (hook == HotHookMask.AfterShuffle)
        {
            if (args.ActorSlot == 0 && effects.Powers.SoulFyshBeckons > 0)
            {
                ushort beckon = rules.GetCardDefId(HotCustomCardId.Beckon);
                for (int i = 0; i < effects.Powers.SoulFyshBeckons && !scratch.NeedsChoice; i++)
                    HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, beckon,
                        HotPileKind.Draw, dstOffset: -2, createdByPlayer: false);
            }
            if (args.ActorSlot == 0 && s.Player.CurrentHp > 0 && effects.Powers.AeonglassWithers != null)
                FakeUpgradeWithers(ref s, rules);
            if ((effects.Enemy & EnemyEffects.EndlessRotation) != 0 && args.ActorSlot == 0 && s.Player.CurrentHp > 0)
                for (int i = 0; i < s.HandCount; i++)
                {
                    if ((s.Cards[i].Flags & HotCardFlags.CostsX) != 0)
                        continue;
                    HotCombatEngine.EnsureCardUid(ref s, i);
                    HotCostModifiers.AddEnergyModifier(ref s.Cards[i], ref cold, 1, isAbsolute: false,
                        expiration: (int)LocalCostModifierExpiration.EndOfTurn, isReduceOnly: false);
                }
            return;
        }

        if (hook == HotHookMask.AfterCardExhausted)
        {
            if (effects.Powers.EnemyBranch is { } branch && args.ActorSlot == 0 && s.Player.CurrentHp > 0)
                ApplyEnemyCorruptedBranch(ref s, ref cold, rules, scratch, branch);
            return;
        }

        if (hook == HotHookMask.ShouldDraw)
        {
            if (effects.Powers is { InspectSlot: >= 0 } inspect && args.BoolFlag && args.ActorSlot == 0
                && !args.FromHandDraw && s.Player.CurrentHp > 0
                && (s.CurrentSide != HotCombatSide.Player || (PlayerTurnPhase)s.PlayerPhase
                    is not (PlayerTurnPhase.None or PlayerTurnPhase.Start or PlayerTurnPhase.AutoPrePlay))
                && s.RelicStates[inspect.InspectSlot].Current < inspect.InspectLimit)
            {
                s.RelicStates[inspect.InspectSlot].Current++;
                args.BoolFlag = false;
            }
            return;
        }

        if (effects.Powers.EnemyBasicsSlot >= 0)
        {
            ref int plays = ref s.RelicStates[effects.Powers.EnemyBasicsSlot].Current;
            if (hook == HotHookMask.BeforeSideTurnStart)
                plays = 0;
            else if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !args.IsAutoPlay
                && args.PlayIndex == 0 && s.Player.CurrentHp > 0)
                plays++;
        }

        if (hook == HotHookMask.AfterCardPlayed && effects.Powers.Feed is { } feed)
            ApplyFeedUpgrade(ref s, ref cold, rules, scratch, in args, feed);

        if (effects.Powers.EnemyAttackCostSlot >= 0)
        {
            ref int attackCount = ref s.RelicStates[effects.Powers.EnemyAttackCostSlot].Current;
            if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player)
                attackCount = 0;
            else if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0 && !args.IsAutoPlay
                && args.PlayIndex == 0 && args.CardDefId > 0 && rules.Cards[args.CardDefId].Type == CardType.Attack)
                attackCount = (attackCount + 1) % effects.Powers.EnemyAttackCostPeriod;
        }

        if (hook == HotHookMask.AfterCardPlayed)
        {
            if (effects.Powers.TanksShieldBlock > 0 && args.ActorSlot == 0 && args.PlayIndex == 0 && !args.IsAutoPlay
                && args.CardDefId > 0 && rules.Cards[args.CardDefId].Type == CardType.Attack)
            {
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                {
                    byte slot = s.ActiveEnemyRoster[i];
                    if ((s.Enemies[slot].Vital.Flags & HotCreatureFlags.Alive) != 0)
                        HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, (byte)(3 + slot),
                            effects.Powers.TanksShieldBlock, isCardBlock: false, args.CardIdx, args.CardDefId, isUnpowered: true);
                }
            }
            if (effects.Powers.EnemyAncientWineHeal > 0m && args.ActorSlot == 0
                && args.PlayIndex == 0 && !args.IsAutoPlay && args.CardDefId > 0
                && rules.Cards[rules.Cards[args.CardDefId].CanonicalDefId].Type == CardType.Skill)
            {
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                {
                    byte enemy = s.ActiveEnemyRoster[i];
                    if (!HotCombatEngine.IsValidEnemyTarget(in s, enemy))
                        continue;
                    byte slot = (byte)(3 + enemy);
                    int maxHp = s.Enemies[enemy].Vital.MaxHp;
                    int heal = HextechEnemyHexContext.FractionOfMaxHp(maxHp, effects.Powers.EnemyAncientWineHeal);
                    HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, slot, heal);
                }
            }

            if (effects.Powers.EnemyMasterOfDuality)
                ApplyEnemyDualityLoss(ref s, ref cold, rules, scratch, in args, effects.Powers);
            if (effects.Powers.EnemySolidTimeAmount > 0)
                ApplyEnemySolidTime(ref s, ref cold, rules, scratch, in args, effects.Powers);
            if (effects.Powers.Archmage is { Slot: >= 0 } archmage)
                ApplyArchmage(ref s, ref cold, rules, in args, archmage);
            if (IsHungerPlay(rules, effects.Powers, in args) && args.PlayIndex == 0
                && s.RelicStates[effects.Powers.HungerSlot].Current < effects.Powers.HungerLimit)
                s.RelicStates[effects.Powers.HungerSlot].Current++;
            if (effects.Powers is { GripSlot: >= 0 } grip && args.ActorSlot == 0
                && args.PlayIndex == 0 && !args.IsAutoPlay && s.Player.CurrentHp > 0
                && ++s.RelicStates[grip.GripSlot].Current >= grip.GripThreshold)
            {
                s.RelicStates[grip.GripSlot].Current = 0;
                HotCombatEngine.LoseEnergy(ref s, 1);
            }
            if ((effects.Enemy & EnemyEffects.MirrorReflection) != 0
                && args.ActorSlot == 0 && args.PlayIndex == 0 && !args.IsAutoPlay
                && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
                && !HotCombatEngine.IsOverOrEnding(in s))
            {
                HotCardDef def = rules.Cards[args.CardDefId];
                int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, args.CardUid);
                if (index >= 0 && def.Rarity == CardRarity.Basic && (def.IsStrikeTag || def.IsDefendTag))
                {
                    HotCard clone = HotRelics.CloneCardWithCostOverflow(ref s, ref cold, rules, index);
                    HotColdSidecar.CloneDecimalVar(ref cold, args.CardUid, clone.CardUid);
                    HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in clone,
                        HotPileKind.Discard, dstOffset: 0, createdByPlayer: false);
                }
            }
            if (effects.Powers.EnemyApotheosis && !scratch.NeedsChoice && args.ActorSlot == 0
                && args.PlayIndex == 0 && !args.IsAutoPlay && !HotCombatEngine.IsOverOrEnding(in s))
                ApplyEnemyApotheosis(ref s, ref cold, rules, args.CardUid);

            if (!scratch.NeedsChoice && effects.Powers.CorruptHeartDamage > 0 && args.ActorSlot == 0
                && args.PlayIndex == 0 && !args.IsAutoPlay && s.Player.CurrentHp > 0)
            {
                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot: 0xFF, targetSlot: 0,
                    baseDamage: effects.Powers.CorruptHeartDamage, isPoweredAttack: false, isUnblockable: false);
            }
            return;
        }

        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Enemy
            && (effects.Enemy & EnemyEffects.Sturdy) != 0)
        {
            for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
            {
                byte slot = (byte)(3 + s.ActiveEnemyRoster[i]);
                ref HotCreature enemy = ref HotCombatEngine.GetCreatureRef(ref s, slot);
                if (enemy.CurrentHp <= 0)
                    continue;
                decimal fraction = enemy.CurrentHp * 2L < enemy.MaxHp ? 0.04m : 0.02m;
                int heal = HextechEnemyHexContext.FractionOfMaxHp(enemy.MaxHp, fraction);
                HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, slot, heal);
            }
            return;
        }

        if (hook == HotHookMask.ModifyCardPlayResultLocation)
        {
            if (args.ActorSlot == 0 && (effects.Enemy & EnemyEffects.SomethingForNothing) != 0
                && SomethingForNothingRune.IsZeroCostPlay(args.EnergySpent))
                args.ResultPile = (byte)HotPileKind.Exhaust;
            if (IsHungerPlay(rules, effects.Powers, in args)
                && s.RelicStates[effects.Powers.HungerSlot].Current < effects.Powers.HungerLimit)
                args.ResultPile = (byte)HotPileKind.Exhaust;
            if (effects.Powers.VampireCrawlerEntry != null && args.ActorSlot == 0)
                _vampireResultPile = args.ResultPile;
            return;
        }

        if (args.Side != HotCombatSide.Player || s.Player.CurrentHp <= 0)
            return;

        if (effects.Powers.FeyMagicSlot >= 0)
            ApplyEnemyFeyMagic(ref s, ref cold, rules, scratch, hook, in args, effects.Powers.FeyMagicSlot);

        if (scratch.NeedsChoice || effects.OmniDragonSoul is not { Tier: > 0 } omni)
            return;

        int roll = StableOmniDragonSoulIndex(omni, s.RoundNumber);
        HotPowerId power = roll switch
        {
            0 => HotPowerId.WeakPower,
            1 => HotPowerId.FrailPower,
            _ => HotPowerId.VulnerablePower,
        };
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF, power, omni.Tier);
    }

    private static bool IsHungerPlay(HotRules rules, PowerEffects effects, in HotHookArgs args)
        => effects.HungerSlot >= 0 && args.ActorSlot == 0 && !args.IsAutoPlay
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].Type != CardType.Power;

    // Harmony shares __state between callbacks on the same declaring type. Mikael's Blessing
    // already uses a separate boolean state on ResolveMovedCardInPlay.
    private static class EffectivePlayEnergyScope
    {
        internal static void Capture(int energyValue, out int __state)
        {
            __state = _effectivePlayEnergy;
            _effectivePlayEnergy = energyValue;
        }

        internal static void Restore(int __state) => _effectivePlayEnergy = __state;
    }

    private static int StableOmniDragonSoulIndex(OmniDragonSoulEffect effect, int round)
    {
        const ulong offset = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        ulong hash = offset;
        static void Add(ref ulong value, string text)
        {
            unchecked
            {
                foreach (char ch in text)
                {
                    value ^= ch;
                    value *= prime;
                }
            }
        }

        Add(ref hash, effect.Seed);
        Add(ref hash, "|act:");
        Add(ref hash, effect.Act.ToString(CultureInfo.InvariantCulture));
        Add(ref hash, "|floor:");
        Add(ref hash, effect.Floor.ToString(CultureInfo.InvariantCulture));
        Add(ref hash, "|enemy-omni-dragon-soul-debuff");
        Add(ref hash, "|");
        Add(ref hash, round.ToString(CultureInfo.InvariantCulture));
        unchecked
        {
            hash ^= hash >> 33;
            hash *= 0xff51afd7ed558ccdUL;
            hash ^= hash >> 33;
            hash *= 0xc4ceb9fe1a85ec53UL;
            hash ^= hash >> 33;
        }
        return (int)(hash % 3);
    }

    private static decimal EnemyBlockAndHealMultiplier(in CombatHotState s, CombatEffects effects)
        => effects.StatsMultiplier * effects.Powers.GoliathSustainMultiplier * EnemyAnthonyBiasMultiplier(in s, effects.Powers) * ((effects.Enemy & EnemyEffects.FirstAidKit) != 0 ? 1.25m : 1m)
            * ((effects.Enemy & EnemyEffects.GoldenSpatula) != 0 ? 0.5m : 1m);

    private static void ModifyEnemyBlock(ref CombatHotState s, HotRules rules, byte targetSlot, ref decimal __result)
    {
        if (IsEnemyFeasting(in s, rules, targetSlot))
        {
            __result = 0m;
            return;
        }
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;
        if (targetSlot >= 3)
            __result *= EnemyBlockAndHealMultiplier(in s, effects) * EnemyVitalityMultiplier(ref s, targetSlot, effects)
                * effects.Powers.EnemyOverflowMultiplier;
        else if (targetSlot == 0)
            __result *= effects.Powers.ProtectionForgeSustain * effects.Powers.MoreTheMerrierBlock * effects.Powers.PlayerFirstAidBlock * effects.Powers.PlayerGoldenSpatulaBlock * (effects.Powers.BackToBasics ? BackToBasicsMultiplier : 1m);
    }

    private static bool ModifyEnemyHeal(ref CombatHotState s, HotRules rules, byte targetSlot, ref int amount, ref int __result)
    {
        if (amount <= 0 || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return true;
        if (targetSlot < 3)
        {
            if (targetSlot == 0)
            {
                decimal multiplier = GetNineDragonHealing(in s, effects.Powers.Feed) * effects.Powers.ProtectionForgeSustain * (effects.Powers.MoreTheMerrierHeal ?? 1m) * effects.Powers.PlayerFirstAidHeal * effects.Powers.PlayerGoldenSpatulaHeal * (effects.Powers.BackToBasics ? BackToBasicsMultiplier : 1m);
                amount = (int)Math.Min(int.MaxValue, decimal.Truncate(amount * multiplier));
                amount = CapGlassCannonHeal(in s, amount, effects.Powers.PlayerGlassCannonHealCap);
            }
            return true;
        }

        if (IsEnemyFeasting(in s, rules, targetSlot))
        {
            __result = 0;
            return false;
        }

        decimal requested = _proteinShakeHealRequest ?? amount;
        _proteinShakeHealRequest = null;
        amount = (int)Math.Min(int.MaxValue, decimal.Truncate(requested * EnemyBlockAndHealMultiplier(in s, effects) * EnemyVitalityMultiplier(ref s, targetSlot, effects)));
        if (effects.Powers.GlassCannonDamage > 1m)
        {
            ref HotCreature enemy = ref HotCombatEngine.GetCreatureRef(ref s, targetSlot);
            int cap = (int)decimal.Floor(enemy.MaxHp * GlassCannonEnemyHex.HealCapPercent);
            amount = Math.Min(amount, Math.Max(0, cap - enemy.CurrentHp));
        }
        if (amount > 0 && TryQueueProteinShakeBlock(ref s, rules, targetSlot, amount, effects.Powers.ProteinShakeSlot))
        {
            __result = 0;
            return false;
        }
        return true;
    }

    private static int CapGlassCannonHeal(in CombatHotState s, int amount, decimal? cap)
    {
        // The native healing prefix leaves revival healing alone.
        if (cap is not { } percent || s.Player.CurrentHp <= 0)
            return amount;
        return (int)HextechCombatHooks.ClampHealAmountToCap(s.Player.CurrentHp, s.Player.MaxHp, amount, percent);
    }

    private static void CapPostCombatGlassCannonHeal(in CombatHotState s, HotRules rules, ref int __result)
    {
        if (__result > 0 && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            __result = CapGlassCannonHeal(in s, __result, effects.Powers.PlayerGlassCannonHealCap);
    }

    private static void DoubleMiseryDebuffs(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte targetSlot)
    {
        if (targetSlot < 3 || !HotCombatEngine.IsValidEnemyTarget(in s, targetSlot - 3)
            || s.Enemies[targetSlot - 3].DeathPhase != HotDeathPhase.None)
            return;

        for (int r = 0; r < s.RosterCount; r++)
        {
            byte enemy = s.ActiveEnemyRoster[r];
            if (enemy != targetSlot - 3 && HotCombatEngine.IsValidEnemyTarget(in s, enemy)
                && s.Enemies[enemy].DeathPhase == HotDeathPhase.None)
                return;
        }

        // Snapshot before reapplying. Power hooks can mutate the list during application.
        Span<(ushort DefId, int Amount)> debuffs = stackalloc (ushort, int)[HotLimits.MaxPowers];
        int count = 0;
        for (int i = 0; i < s.PowerCount; i++)
        {
            HotPower power = s.Powers[i];
            if (power.OwnerSlot == targetSlot && power.Amount > 0
                && rules.Powers[power.PowerDefId].Type == PowerType.Debuff)
                debuffs[count++] = (power.PowerDefId, power.Amount);
        }

        for (int i = 0; i < count && !scratch.NeedsChoice; i++)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, targetSlot, 0,
                debuffs[i].DefId, debuffs[i].Amount, isCardSource: true);
    }

    private static IEnumerable<CodeInstruction> SplitCentennialPuzzleDraws(IEnumerable<CodeInstruction> instructions)
    {
        var draw = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.DrawCards) && method.GetParameters().Length == 6);
        var code = instructions.ToList();
        int call = Enumerable.Range(2, code.Count - 2).Single(i => code[i].Calls(draw)
            && code[i - 2].opcode == OpCodes.Ldc_I4_3 && code[i - 1].opcode == OpCodes.Ldc_I4_0);
        code[call].operand = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(DrawCentennialPuzzleCards));
        return code;
    }

    private static int DrawCentennialPuzzleCards(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int count, bool fromHandDraw)
    {
        int drawn = 0;
        for (int i = 0; i < count && !scratch.NeedsChoice; i++)
            drawn += HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, 1, fromHandDraw);
        return drawn;
    }

    private static IEnumerable<CodeInstruction> InsertEnemyHexSpawnHooks(IEnumerable<CodeInstruction> instructions)
    {
        // Combat modifiers run after player relics and before run modifiers and Dominion.
        var code = instructions.ToList();
        var murderous = AccessTools.PropertyGetter(typeof(HotRules), nameof(HotRules.HasMurderousModifier));
        int getter = code.FindIndex(instruction => instruction.Calls(murderous));
        if (getter < 1 || code[getter - 1].opcode != OpCodes.Ldarg_2)
            throw new InvalidOperationException("Could not locate the enemy spawn modifier phase.");

        int insertion = getter - 1;
        var loadState = new CodeInstruction(OpCodes.Ldarg_0);
        loadState.labels.AddRange(code[insertion].labels);
        code[insertion].labels.Clear();
        code.InsertRange(insertion,
        [
            loadState, new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Ldarg_S, (byte)5),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ApplyEnemyMaxHpOnSpawn))),
        ]);
        return code;
    }

    private static void ApplyEnemyMaxHpOnSpawn(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte newEnemySlot, byte newOwnerSlot)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        // Existing enemies already carry native scaling in the live snapshot.
        ref HotCreature enemy = ref s.Enemies[newEnemySlot].Vital;
        int baseHp = enemy.MaxHp;
        decimal scale = EnemyPersistentMaxHpMultiplier(in s, effects);
        ApplyEnemyMaxHpScale(ref enemy, rules, scale);
        ApplyGlassCannonOpeningHp(ref enemy, effects.Powers);
        if (effects.Powers.TankEngineSlot >= 0)
            InitializeSpawnedTankEngine(ref s, effects.Powers.TankEngineSlot, newEnemySlot, baseHp, scale != 1m);
        if (effects.Powers.EntomancerHpMultiplier.HasValue && enemy.CurrentHp > 0 && !scratch.NeedsChoice)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, newOwnerSlot, newOwnerSlot, HotPowerId.PersonalHivePower, 1);
    }

    private static void ApplyGlassCannonOpeningHp(ref HotCreature enemy, PowerEffects powers)
    {
        if (powers.GlassCannonDamage > 1m)
            enemy.CurrentHp = Math.Min(enemy.CurrentHp,
                HextechEnemyHexContext.FractionOfMaxHp(enemy.MaxHp, GlassCannonEnemyHex.HealCapPercent));
    }

    private static void ApplyEnemyMaxHpScale(ref HotCreature vital, HotRules rules, decimal scale)
    {
        if (scale == 1m)
            return;
        int maxHp = (int)Math.Clamp(decimal.Floor(vital.MaxHp * scale), 1m, int.MaxValue);
        vital.CurrentHp = rules.IsFurCoatActiveInCurrentRoom && rules.HasRelic(HotRelicId.FurCoat)
            ? 1 : (int)Math.Min(maxHp, (long)vital.CurrentHp + maxHp - vital.MaxHp);
        vital.MaxHp = maxHp;
    }
}
