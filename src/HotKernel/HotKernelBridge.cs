using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [Flags]
    private enum EnemyEffects : ulong
    {
        None = 0,
        BigStrength = 1,
        HeavyHitter = 2,
        Judicator = 4,
        GiantSlayer = 8,
        MindOverMatter = 16,
        StatsOnStatsOnStats = 32,
        MikaelsBlessing = 64,
        HailToTheKing = 128,
        Compensation = 256,
        OmniDragonSoul = 512,
        ForgottenSoul = 1024,
        FrostWraith = 2048,
        ProtectiveVeil = 4096,
        SomethingForNothing = 8192,
        Sturdy = 16384,
        MirrorReflection = 32768,
        JeweledGauntlet = 65536,
        FinalForm = 131072,
        Cerberus = 262144,
        Inklet = 524288,
        IGrip = 1048576,
        FanTheHammer = 2097152,
        EightPennyGate = 4194304,
        PandorasBox = 8388608,
        LagavulinMatriarch = 16777216,
        Archmage = 33554432,
        DivineIntervention = 67108864,
        BloodPact = 134217728,
        EscapePlan = 268435456,
        CantTouchThis = 536870912,
        FirstAidKit = 1073741824,
        Queen = 2147483648,
        GoldenSpatula = 4294967296,
        ProteinShake = 8589934592,
        PhrogParasite = 17179869184,
        PhantasmalGardener = 34359738368,
        Myte = 68719476736,
        InfestedPrism = 137438953472,
        CorruptHeart = 274877906944,
        HandOfBaron = 549755813888,
        ReforgedHelmet = 1099511627776,
        AstralBody = 2199023255552,
        FossilStalker = 4398046511104,
        TestSubject = 8796093022208,
        NearDeathFeast = 17592186044416,
        ILookClosely = 35184372088832,
        SpinyToad = 70368744177664,
        AncientStatue = 140737488355328,
        CeremonialBeast = 281474976710656,
        Tormentor = 562949953421312,
        CorruptedBranch = 1125899906842624,
        Porcupine = 2251799813685248,
        MiserableFate = 1UL << 52,
        Enlightenment = 1UL << 53,
        SingularityAI = 1UL << 54,
        Byrdonis = 1UL << 55,
        BrutalForce = 1UL << 56,
        Repulsor = 1UL << 57,
        StatsOnStats = 1UL << 58,
        TungstenRod = 1UL << 59,
        ManipulateReality = 1UL << 60,
        TwiceThrice = 1UL << 61,
        Goldrend = 1UL << 62,
        EndlessRotation = 1UL << 63,
    }

    private sealed record SwiftAndSafeEffect(string Entry, short CardsNeeded, short Artifact);
    private sealed record FanTheHammerEffect(string Entry, short Replays, decimal DamageMultiplier, int Slot);
    private sealed record OmniDragonSoulEffect(int Tier, string Seed, int Act, int Floor);
    private sealed record InfiniteLoopEffect(string Entry, int Energy);
    private sealed record ExplosionArtEffect(string Entry, int Cards);
    private sealed record BlockForgeEffect(string Entry, int Block);
    private sealed record StarsForgeEffect(string Entry, int Stars, HotHookMask Hook);
    private sealed record CombatEffects(EnemyEffects Enemy, decimal JudicatorBonus,
        decimal PlayerDamageMultiplier, int PlayerHeavyHitterCount, SwiftAndSafeEffect? SwiftAndSafe,
        string? TapDanceEntry, int MindCost, int MindSlot, decimal StatsMultiplier,
        string? ForgottenSoulEntry, int MikaelLimit, int MikaelSlot, decimal KingSustainPercent,
        FanTheHammerEffect? FanTheHammer, OmniDragonSoulEffect? OmniDragonSoul, int CompensationSlot,
        InfiniteLoopEffect? InfiniteLoop, bool DeviantCognition, PowerEffects Powers, ExplosionArtEffect? ExplosionArt,
        BlockForgeEffect? BlockForge, string? SummonForthEntry, StarsForgeEffect[] StarsForges, JeweledGauntletEffect? JeweledGauntlet);
    private sealed record RootCapture(HextechMayhemModifier? Modifier, CombatEffects Effects, CombatState State);

    private static readonly ConditionalWeakTable<HotCombatRulesSnapshot, CombatEffects> CapturedRules = new();
    [ThreadStatic] private static RootCapture? _capture;
    private static bool _ready;

    internal static void Install(Harmony harmony)
    {
        Patch(harmony, typeof(HotRootBuilder), nameof(HotRootBuilder.BuildFromLive),
            prefix: nameof(BeginCapture), postfix: nameof(CompleteCapture), finalizer: nameof(EndCapture));
        Patch(harmony, typeof(VanillaRootGate), "CheckModel", prefix: nameof(AllowCapturedModel));
        Patch(harmony, typeof(HotCombatEngine), "ComputeModifiedDamage", postfix: nameof(ModifyHextechDamage));
        Patch(harmony, typeof(HotCombatRulesSnapshot), nameof(HotCombatRulesSnapshot.Append),
            postfix: nameof(AppendEffects));
        Patch(harmony, typeof(PlayerTurnSetupCoordinator), nameof(PlayerTurnSetupCoordinator.TryInterceptSetup),
            prefix: nameof(AllowTurnSetup));
        Patch(harmony, typeof(ContinuationStamp), nameof(ContinuationStamp.CaptureLive),
            finalizer: nameof(HandleUnavailableLiveStamp));
        Patch(harmony, typeof(HotRootBuilder), "ClassifyRelicSpecial", postfix: nameof(ClassifySwiftAndSafe));
        Patch(harmony, typeof(HotRootBuilder), "BuildRelicHooksByBit", prefix: nameof(DefineSwiftAndSafe));
        Patch(harmony, typeof(HotRootBuilder), "CaptureLiveRelicState", postfix: nameof(CaptureSwiftAndSafe));
        Patch(harmony, typeof(HotRelics), nameof(HotRelics.DispatchRelicHook), prefix: nameof(DispatchSwiftAndSafe));
        InstallAdditionalEffects(harmony);
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.GainEnergy), prefix: nameof(DeferSpinToWinEnergy));
        InstallSoulAndEnemyEffects(harmony);
        InstallPowerEffects(harmony);
        InstallBladeWaltz(harmony);
        InstallOrbOverflow(harmony);
        InstallAutomatonContract(harmony);
        InstallBackToBasics(harmony);
        InstallTwilightVeil(harmony);
        InstallEnergyForger(harmony);
        InstallEvolutionForge(harmony);
        InstallPrelude(harmony);
        InstallFeedUpgrade(harmony);
        InstallEnemyDualWield(harmony);
        InstallDefendUpgrade(harmony);
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ExecuteAllEnemiesAttack),
            prefix: nameof(ApplyWhirlwindUpgrade));
        InstallJeweledGauntlet(harmony);
        InstallNearDeathFeast(harmony);
        InstallEnemySoulEater(harmony);
        InstallDrawYourSword(harmony);
        InstallTormentor(harmony);
        InstallPrecisionCognition(harmony);
        InstallUniversalScope(harmony);
        Patch(harmony, typeof(HotRegentNecro), nameof(HotRegentNecro.Forge), postfix: nameof(GenerateKingdomArmyMinion));
        InstallPartingShot(harmony);
        InstallEnlightenment(harmony);
        InstallBigKnife(harmony);
        InstallPlayerBlueCandleMedkit(harmony);
        InstallPlayerEndlessRotation(harmony);
        InstallManipulateReality(harmony);
        InstallMiseryCardSource(harmony);
        Patch(harmony, typeof(HotRegentNecro), "TryExecuteCustomCardBody", prefix: nameof(PlayUpgradedCrashLanding));
        InstallNightmare(harmony);
        InstallDuffsVintage(harmony);
        Patch(harmony, typeof(HotPiles), nameof(HotPiles.ShuffleDiscardIntoDraw), postfix: nameof(ApplyEnemyRecycleBin));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotFoolTarot), nameof(HotFoolTarot.TryDispatchPowerHook)),
            prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(CaptureDeadeyeDamage)),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ApplyDeadeyeDamage)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplaceFoolPowerTarotIndexer)));
        InstallCardExhaustUpgrades(harmony);
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ApplyPowerById), prefix: nameof(ApplyUpgradedCardPower));
        InstallStormUpgrade(harmony);
        InstallJackpotUpgrade(harmony);
        Patch(harmony, typeof(HotRelics), "HandleShouldClearBlock", prefix: nameof(KeepSeparateOpeningBlockGrants));
        Patch(harmony, typeof(HotCombatEngine), "TriggerAfterBlockClearedPowers", postfix: nameof(GrantOpeningRelicBlock));
        Patch(harmony, typeof(HotCombatEngine), "PreviewDamageCap", postfix: nameof(ApplyEnemyTungstenRod));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchPlayerTurnStartHooks),
            postfix: nameof(ApplyLatePlayerTurnStartEffects));
        InstallBrandGrowth(harmony);
        Patch(harmony, typeof(HotRootBuilder.BuilderContext), nameof(HotRootBuilder.BuilderContext.EnsureEnchantmentDef),
            postfix: nameof(DefineUniversalSpiral));
        _ready = true;
    }

    private static void Patch(Harmony harmony, Type type, string method, string? prefix = null,
        string? postfix = null, string? finalizer = null)
    {
        static HarmonyMethod? Handler(string? name) => name == null
            ? null : new HarmonyMethod(typeof(HotKernelBridge), name);

        MethodInfo original = AccessTools.DeclaredMethod(type, method)
            ?? throw new MissingMethodException(type.FullName, method);
        harmony.Patch(original, prefix: Handler(prefix), postfix: Handler(postfix), finalizer: Handler(finalizer));
    }

    private static bool IsSupportedRelic(AbstractModel? model)
        => model is SwiftAndSafeRune or BigStrengthRune or GlassCannonRune or HeavyHitterRune or TapDanceRune or ForgottenSoulRune
            or BoneGuardRune or BigKnifeRune or ImmortalBoneRune or VampireCrawlerRune or MyriadSwordsRune or NineDragonPowerRune or GrowingStrongerRune or HittingStrideRune or DeadeyeRune or KingdomArmyRune or SendThemInRune or UniversalScopeRune or MoreUniversalScopeRune or MostUniversalScopeRune or DualWieldRune or JeweledGauntletRune or FanTheHammerRune or BulletTimeUpgradeRune or InfiniteLoopRune or EurekaRune or DeviantCognitionRune or BurningInterestRune or InfernalConduitRune or TauntRune or BodyguardUpgradeRune or SoulUpgradeRune or WhirlwindUpgradeRune or MadScientistRune or OrbSymbiosisRune or HappyAccidentRune or ClawUpgradeRune or BrandUpgradeRune or ExplosionArtRune
            or BlockForge or PreparedForge or VigorForge or NecrobinderForge or SummonForge or SummonForthRune or StarsForge or SilverStarsForge or CantTouchThisRune or CorruptedBranchRune
            or UltimateRefreshRune or HastyScribbleRune or FirstAidKitRune or UnbrokenSongRune or MyShiniesUpgradeRune or FeedUpgradeRune or BorrowedTimeUpgradeRune or CrashLandingUpgradeRune or ReflectUpgradeRune or DefendUpgradeRune or StrikeUpgradeRune or EightPennyGateRune or PrecisionCognitionRune or DrawYourSwordRune or CoreOverloadRune or VoltaicUpgradeRune or TarotClothRune or BladeWaltzRune or BloodthirstRune or ColorDiscoveryRune or GiantSlayerRune or PactsEndUpgradeRune or HangUpgradeRune or ScaredStiffRune or LifeFlowRune or SingularityAIRune or BlankCheckRune or GoldrendRune or BashUpgradeRune or RageUpgradeRune or GroundedRune or HeldShotRune or TriPrismRune or TanksShieldRune or StormUpgradeRune or ArcanePunchRune or RekindleRune or UnsealedThroneRune or ClownCollegeRune or MixedFeelingsRune or ViolentChordUpgradeRune
            or BackToBasicsRune or CircleOfDeathRune or PartingShotRune or MasterOfDualityRune or FuriousGlareRune or CorpseExplosionRune or ShrinkRayRune or GrandFinaleUpgradeRune or SkyDrillUpgradeRune or VenerateUpgradeRune or GalacticGiftRune or RallyingCallRune or CorrosiveWaveUpgradeRune or JackpotUpgradeRune or OblivionUpgradeRune or MiseryRune or MiseryUpgradeRune or RoyaltiesUpgradeRune or OminousPactRune or ThreeSacredTreasuresQuestRune or WoogletsWitchcapQuestRune or IcathiasFallQuestRune or SpeedDemonRune or GoldenSpatulaRune or OvertoneRune or EarthAwakensRune or EndlessRotationRune or DevilsDanceRune or BlueCandleMedkitRune or GiantSerpentsFangRune or DoubleExistenceRune or ThoughtOverwriteRune or SomethingFromNothingRune
            // Combat entry and BeforeCombatStart effects are already in the live root, even at turn-one setup.
            or BadgeBrothersRune or BeginningAndEndRune or EasyDoesItRune or ForbiddenGrimoireRune or GhostFormRune
            or HardBonesRune or KeystoneHunterRune or MonarchsGazeRune or OverlordBloodArmorRune or StartupRoutineRune
            or SuperBrainRune or SwordsmanshipRune or SymphonyOfWarRune or ThornmailRune or UnmovableMountainRune
            or SilverHpForge or GoldHpForge or PrismaticLifeForge or AdroitForge or SlumberingEssenceForge
            or DrawForge or RecoveryForge or HourglassForge or EnergyForge or AimForge or StretchForge
            or SilverOrbForge or OrbSlotForge or ForgingForge
            or WizardlyThinkingRune or PreludeRune or ManipulateRealityRune
            or ArrowForge or ArtifactForge or BufferForge or ConstitutionForge or DarkEmbraceForge or DexterityForge
            or DisasterForge or EchoForge or FireworksForge or FleshForge or FocusForge or GoldFocusForge
            or JuggernautForge or NoxiousFumesForge or PlatingForge or PocketForge or PrismaticArtifactForge
            or RegenForge or RitualForge or ShrinkForge or SilverPlatingForge or SilverRecoveryForge or SlipperyForge
            or StrengthForge or GoldProtectionForge or SilverProtectionForge or ProtectionForge or AttackForge or GoldAttackForge or SilverAttackForge or ThornsForge or VenomForge or VoidForge
            // Stored powers and Reaper Form use native first-turn setup before capture.
            or DemonFormUpgradeRune or EchoFormUpgradeRune or MythicFormUpgradeRune or ReaperFormUpgradeRune or SerpentFormUpgradeRune or VoidFormUpgradeRune or SolidTimeRune
            // Acquisition and room rewards leave their resulting models and values in live state.
            or EmbersForge or FortuneForge or GlamForge or GoldLifeForge or GoldScissorsForge or GoldUpgradeForge
            or LifeForge or MomentumForge or ScissorsForge or SoulsPowerForge or SpiralForge or VigorousForge or SteadyForge or SwiftForge or UpgradeForge
            or AttackDefenseUnityRune or BarbarianWayRune or DiceManiacRune or DonationRune or DoubleVisionRune or ExtremeSpeedRune
            or CarefulSelectionRune or MoreTheMerrierRune or HailToTheKingRune or GodslayerRune or GoldCardCustomerRune or GoodLuckRune or HattrickRune
            or HundredRefinementsRune or JinlianBoxRune or MirrorReflectionRune or MobileHomeRune
            or NonupeipeGenerosityRune or OrobasBlessingRune or PortableSleepingBagRune or TezcatarasMercyRune
            or PrismaticEggRune or CrossOrbRune or RedEnvelopeRune or MindOverMatterRune or ReforgedHelmetRune or DuffsVintageRune or UpgradeRune or NightmareRune or WatchOutGrapefruitRune or RibbitRune or StatsRune or StatsOnStatsRune or StatsOnStatsOnStatsRune or StokeRune or VakuuMockeryRune;

    private static bool IsHextechModel(AbstractModel? model)
        => model?.GetType().Assembly == typeof(ModEntry).Assembly;

    private static bool HasHextech(CombatState state)
        => state.Modifiers.Any(IsHextechModel)
            || state.RunState?.Modifiers.Any(IsHextechModel) == true
            || state.Players.Any(player => player.Relics.Any(IsHextechModel));

    private static IncompatibleGameplayModException Unsupported(string subject)
        => new("HextechRunes", "HextechRunes", subject, "HextechSolverCompat");

    private static void BeginCapture(CombatState state, out RootCapture? __state)
    {
        __state = _capture;
        _capture = null;
        if (!_ready || !HasHextech(state))
            return;

        if (state.Players.Count != 1 || state.RunState?.Players.Count != 1
            || HextechPlayerContextHelper.IsNetworkMultiplayerRun())
            throw Unsupported("single-player combat required");

        HextechMayhemModifier? modifier = HextechMayhemModifier.FindIn(state.RunState);
        EnemyEffects effects = EnemyEffects.None;
        decimal judicatorBonus = 0m;
        int mindCost = 0;
        decimal statsMultiplier = 1m;
        int mikaelLimit = 0;
        decimal kingSustainPercent = 0m;
        OmniDragonSoulEffect? omniDragonSoul = null;
        JeweledGauntletEffect? jeweledGauntlet = null;
        Player owner = state.Players[0];
        var powers = new PowerEffects(PersistentOblivion: owner.GetRelic<OblivionUpgradeRune>() != null,
            GrandFinale: owner.GetRelic<GrandFinaleUpgradeRune>() != null,
            PlayerFirstAidBlock: owner.Relics.OfType<FirstAidKitRune>().Where(relic => !relic.IsMelted)
                .Aggregate(1m, (multiplier, _) => multiplier * 1.25m),
            KingForgers: CaptureKingForgers(owner),
            Prelude: HasOpeningPrelude(owner),
            CrashLandingUpgrade: owner.GetRelic<CrashLandingUpgradeRune>() is { IsMelted: false },
            PersistentRage: owner.GetRelic<RageUpgradeRune>() is { IsMelted: false },
            PersistentReflect: owner.GetRelic<ReflectUpgradeRune>() is { IsMelted: false },
            ProtectionForgeSustain: HextechForgeCoefficientHelper.GetSustainMultiplier(owner),
            PlayerFirstAidHeal: owner.Relics.Any(relic => relic is FirstAidKitRune) ? 1.25m : 1m,
            Feed: CaptureFeedUpgrade(owner),
            ClawUpgradeEntry: owner.GetRelic<ClawUpgradeRune>()?.Id.Entry,
            MadScientist: CaptureMadScientist(owner),
            GrowingStronger: CaptureGrowingStronger(owner),
            WhirlwindUpgrade: owner.GetRelic<WhirlwindUpgradeRune>() != null,
            BigKnife: owner.GetRelic<BigKnifeRune>() != null,
            UniversalScope: CaptureUniversalScope(owner),
            KingdomArmy: CaptureKingdomArmy(owner),
            SendThemIn: CaptureSendThemIn(owner),
            DefendUpgrade: owner.GetRelic<DefendUpgradeRune>() != null,
            PlayerSpeedDemonEntry: owner.GetRelic<SpeedDemonRune>() is { IsMelted: false } speedDemonRune ? speedDemonRune.Id.Entry : null,
            BulletTimeUpgrade: owner.GetRelic<BulletTimeUpgradeRune>() is { IsMelted: false },
            SomethingFromNothing: owner.GetRelic<SomethingFromNothingRune>() is { IsMelted: false } something
                ? new(something.Id.Entry, something.DynamicVars.Cards.IntValue) : null,
            ThoughtOverwrite: owner.GetRelic<ThoughtOverwriteRune>() is { IsMelted: false } overwrite
                ? new(overwrite.Id.Entry, overwrite.DynamicVars["Replays"].IntValue) : null,
            DoubleExistenceEntry: owner.GetRelic<DoubleExistenceRune>() is { IsMelted: false } doubleExistence
                ? doubleExistence.Id.Entry : null,
            GiantSerpentsFang: owner.GetRelic<GiantSerpentsFangRune>() is { IsMelted: false } fang
                ? new(fang.Id.Entry, fang.DynamicVars["BlockReductionPercent"].BaseValue / 100m) : null,
            PlayerBlueCandleEntry: owner.GetRelic<BlueCandleMedkitRune>() is { IsMelted: false } blueCandle ? blueCandle.Id.Entry : null,
            PlayerEndlessRotationEntry: owner.GetRelic<EndlessRotationRune>() is { IsMelted: false } rotation ? rotation.Id.Entry : null,
            Overtone: CaptureOvertone(owner),
            EarthAwakens: CaptureEarthAwakens(owner.GetRelic<EarthAwakensRune>()),
            PlayerDevilsDance: CaptureDevilsDance(owner.GetRelic<DevilsDanceRune>()),
            IcathiasFall: CaptureIcathiasFall(owner.GetRelic<IcathiasFallQuestRune>()),
            Witchcap: CaptureWitchcap(owner.GetRelic<WoogletsWitchcapQuestRune>()),
            SacredTreasures: CaptureSacredTreasures(owner.GetRelic<ThreeSacredTreasuresQuestRune>()),
            StrikeUpgrade: owner.GetRelic<StrikeUpgradeRune>() is { IsMelted: false },
            UnbrokenSong: HextechPlayerContextHelper.IsFoolPlayer(owner) && owner.GetRelic<UnbrokenSongRune>() is { IsMelted: false } song
                ? new(song.Id.Entry, song.DynamicVars["StretchPower"].IntValue) : null,
            JackpotUpgrade: owner.GetRelic<JackpotUpgradeRune>() != null,
            CorrosiveWaveUpgrade: owner.GetRelic<CorrosiveWaveUpgradeRune>() is { IsMelted: false },
            Nightmare: owner.GetRelic<NightmareRune>() != null,
            VampireCrawlerEntry: owner.Relics.OfType<VampireCrawlerRune>().FirstOrDefault(rune => !rune.IsMelted)?.Id.Entry,
            MyriadSwordsEntry: owner.Relics.OfType<MyriadSwordsRune>().FirstOrDefault(rune => !rune.IsMelted)?.Id.Entry,
            TriPrism: CaptureTriPrism(owner),
            PlayerJeweledGauntlet: CapturePlayerJeweledGauntlet(owner),
            StormUpgrade: owner.GetRelic<StormUpgradeRune>() != null,
            EchoFormOpeningPlay: owner.GetRelic<EchoFormUpgradeRune>() is { IsMelted: false },
            SerpentFormOpeningPlay: HasOpeningSerpentFormUpgrade(owner),
            MythicFormOpeningPlay: HasOpeningMythicFormUpgrade(owner),
            VoidFormOpeningPlay: HasOpeningVoidFormUpgrade(owner),
            ViolentChordEntry: HextechPlayerContextHelper.IsFoolPlayer(owner)
                ? owner.GetRelic<ViolentChordUpgradeRune>()?.Id.Entry : null,
            HeavenlyDrillEntry: owner.GetRelic<SkyDrillUpgradeRune>()?.Id.Entry,
            BladeWaltzEntry: owner.GetRelic<BladeWaltzRune>() != null
                || owner.PlayerCombatState?.AllCards.Any(card => card is BladeWaltzCard) == true
                ? ModelDb.Card<BladeWaltzCard>().Id.Entry : null,
            TrickMagic:
            owner.GetRelic<ClownCollegeRune>() != null
            || owner.PlayerCombatState?.AllCards.Any(card => card is TrickMagicCard) == true
            || owner.Creature.Powers.Any(power => power is HextechAttackReplayPower));
        if (modifier != null)
        {
            foreach (MonsterHexKind hex in modifier.GetActiveMonsterHexes())
            {
                effects |= hex switch
                {
                    MonsterHexKind.BigStrength => EnemyEffects.BigStrength,
                    MonsterHexKind.HeavyHitter => EnemyEffects.HeavyHitter,
                    MonsterHexKind.Judicator => EnemyEffects.Judicator,
                    MonsterHexKind.GiantSlayer => EnemyEffects.GiantSlayer,
                    MonsterHexKind.MindOverMatter => EnemyEffects.MindOverMatter,
                    MonsterHexKind.Stats => EnemyEffects.None, // Captured in the shared stats multiplier.
                    MonsterHexKind.StatsOnStats => EnemyEffects.StatsOnStats,
                    MonsterHexKind.TungstenRod => EnemyEffects.TungstenRod,
                    MonsterHexKind.ManipulateReality => EnemyEffects.ManipulateReality,
                    MonsterHexKind.Loop => EnemyEffects.None, // Captured as a hand draw modifier.
                    MonsterHexKind.TwiceThrice => EnemyEffects.TwiceThrice,
                    MonsterHexKind.LightEmUp or MonsterHexKind.SpeedDemon => EnemyEffects.None, // Captured below.
                    MonsterHexKind.Goldrend => EnemyEffects.Goldrend,
                    MonsterHexKind.DualWield => EnemyEffects.None, // Captured as an enemy attack modifier.
                    MonsterHexKind.ShrinkerBeetle => EnemyEffects.None, // Opening Shrink is captured natively.
                    MonsterHexKind.BlueCandleMedkit or MonsterHexKind.SkulkingColony => EnemyEffects.None,
                    MonsterHexKind.PunchConstruct => EnemyEffects.None, // Artifact after moves with a Defend intent.
                    MonsterHexKind.MechaKnight => EnemyEffects.None, // Captured as an attack move effect.
                    MonsterHexKind.AncientWine => EnemyEffects.None, // Captured as a Skill-triggered heal.
                    MonsterHexKind.LivingFog => EnemyEffects.None, // Skill play cap.
                    MonsterHexKind.AnthonyBias => EnemyEffects.None, // Captured through the permanent deck count.
                    MonsterHexKind.MindToMatter => EnemyEffects.None, // Captured as a max HP coefficient.
                    MonsterHexKind.OwlMagistrate or MonsterHexKind.GlobeHead => EnemyEffects.None, // Captured as custom powers.
                    MonsterHexKind.TankEngine => EnemyEffects.None, // Captured with per-enemy max HP state.
                    MonsterHexKind.SerpentsFang => EnemyEffects.None, // Captured as a damage reaction.
                    MonsterHexKind.BackToBasics => EnemyEffects.None, // Captured as a manual-play limit.
                    MonsterHexKind.VitalitySurge => EnemyEffects.None, // Captured as a live max-HP multiplier.
                    MonsterHexKind.DawnbringersResolve => EnemyEffects.None, // Captured as a damage-threshold reaction.
                    MonsterHexKind.CourageOfColossus => EnemyEffects.None, // Captured as a debuff reaction.
                    MonsterHexKind.ClownCollege => EnemyEffects.None, // Captured as a damage reaction.
                    MonsterHexKind.Upgrade => EnemyEffects.None, // Captured as a manual-play downgrade.
                    MonsterHexKind.SolidTime => EnemyEffects.None, // Captured as a Galvanic application.
                    MonsterHexKind.Chomper => EnemyEffects.None, // Captured as a post-move Status insertion.
                    MonsterHexKind.SoulFysh => EnemyEffects.None, // Captured as an after-shuffle card insertion.
                    MonsterHexKind.TwilightVeil => EnemyEffects.None, // Mirrored after player-side Block gains.
                    MonsterHexKind.VineShambler => EnemyEffects.None, // Captured as a periodic Tangled application.
                    MonsterHexKind.SoulEater => EnemyEffects.None, // Runs at the modifier AfterDeath boundary.
                    MonsterHexKind.GoldCardCustomer => EnemyEffects.None, // Merchant pricing only.
                    MonsterHexKind.RecycleBin => EnemyEffects.None, // Captured as a shuffle-order modifier.
                    MonsterHexKind.DuffsVintage => EnemyEffects.None, // Captured as hand retention and a cost increase.
                    MonsterHexKind.RedEnvelope => EnemyEffects.None, // Natural gold rewards are removed natively.
                    MonsterHexKind.TheForgotten or MonsterHexKind.TheLost or MonsterHexKind.KinPriest => EnemyEffects.None, // Opening debuffs are already in the live root.
                    MonsterHexKind.MadScientist => EnemyEffects.None, // Captured as max-HP scaling and Personal Hive.
                    MonsterHexKind.Vantom => EnemyEffects.None, // Opening Slippery is already in the live root.
                    MonsterHexKind.SwiftAndSafe => EnemyEffects.None, // Captured as a draw counter.
                    MonsterHexKind.TezcatarasMercy => EnemyEffects.None, // Relic acquisition and combat victory resolve natively.
                    MonsterHexKind.Zealot => EnemyEffects.None, // Captured as a combat-start power.
                    MonsterHexKind.Exoskeleton => EnemyEffects.None, // Captured as a combat-start power.
                    MonsterHexKind.ThievingHopper => EnemyEffects.None, // Captured as an enemy move extension.
                    MonsterHexKind.DeathWarrant => EnemyEffects.None, // Captured as a damage multiplier.
                    MonsterHexKind.BadTaste => EnemyEffects.None, // Captured as a debuff reaction.
                    MonsterHexKind.ChargeUp => EnemyEffects.None, // Captured as a power reaction.
                    MonsterHexKind.SpinToWin => EnemyEffects.None, // Captured as a resource modifier.
                    MonsterHexKind.HauntedShip => EnemyEffects.None, // Opening Dazed cards are already in the live piles.
                    MonsterHexKind.Goliath or MonsterHexKind.LeafSlime or MonsterHexKind.SlimedBerserker or MonsterHexKind.UnmovableMountain
                        or MonsterHexKind.ScrollOfBiting or MonsterHexKind.Aeonglass
                        or MonsterHexKind.TanksShield or MonsterHexKind.WarmogsSpirit or MonsterHexKind.MountainSoul or MonsterHexKind.Nightstalking => EnemyEffects.None, // Captured separately.
                    MonsterHexKind.EndlessRotation => EnemyEffects.EndlessRotation,
                    MonsterHexKind.StatsOnStatsOnStats => EnemyEffects.StatsOnStatsOnStats,
                    MonsterHexKind.MikaelsBlessing => EnemyEffects.MikaelsBlessing,
                    MonsterHexKind.HailToTheKing => EnemyEffects.HailToTheKing,
                    MonsterHexKind.Compensation => EnemyEffects.Compensation,
                    MonsterHexKind.OmniDragonSoul => EnemyEffects.OmniDragonSoul,
                    MonsterHexKind.ForgottenSoul => EnemyEffects.ForgottenSoul,
                    MonsterHexKind.FrostWraith => EnemyEffects.FrostWraith,
                    MonsterHexKind.ProtectiveVeil => EnemyEffects.ProtectiveVeil,
                    MonsterHexKind.SomethingForNothing => EnemyEffects.SomethingForNothing,
                    MonsterHexKind.Sturdy => EnemyEffects.Sturdy,
                    MonsterHexKind.MirrorReflection => EnemyEffects.MirrorReflection,
                    MonsterHexKind.JeweledGauntlet => EnemyEffects.JeweledGauntlet,
                    MonsterHexKind.FinalForm => EnemyEffects.FinalForm,
                    MonsterHexKind.Cerberus => EnemyEffects.Cerberus,
                    MonsterHexKind.Inklet => EnemyEffects.Inklet,
                    MonsterHexKind.IGrip => EnemyEffects.IGrip,
                    MonsterHexKind.FanTheHammer => EnemyEffects.FanTheHammer,
                    MonsterHexKind.EightPennyGate => EnemyEffects.EightPennyGate,
                    MonsterHexKind.ForbiddenGrimoire => EnemyEffects.None, // Native card reward selection.
                    MonsterHexKind.PandorasBox => EnemyEffects.PandorasBox,
                    MonsterHexKind.LagavulinMatriarch => EnemyEffects.LagavulinMatriarch,
                    MonsterHexKind.Archmage => EnemyEffects.Archmage,
                    MonsterHexKind.Doomsday => EnemyEffects.None, // Applies Disintegration before the enemy turn.
                    MonsterHexKind.DivineIntervention => EnemyEffects.DivineIntervention,
                    MonsterHexKind.BloodPact => EnemyEffects.BloodPact,
                    MonsterHexKind.EscapePlan => EnemyEffects.EscapePlan,
                    MonsterHexKind.CantTouchThis => EnemyEffects.CantTouchThis,
                    MonsterHexKind.FirstAidKit => EnemyEffects.FirstAidKit,
                    MonsterHexKind.AttackDefenseUnity => EnemyEffects.None, // Captured as an enemy move effect.
                    MonsterHexKind.FeyMagic => EnemyEffects.None, // Captured as a pending player debuff.
                    MonsterHexKind.DevilsDance => EnemyEffects.None, // Captured as a per-enemy healing trigger.
                    MonsterHexKind.DeathHarvest => EnemyEffects.None, // Captured as a damage-based heal.
                    MonsterHexKind.Bloodthirst => EnemyEffects.None, // Captured as a damage-based heal.
                    MonsterHexKind.ShrinkRay or MonsterHexKind.Firebrand or MonsterHexKind.OminousPact or MonsterHexKind.Corrosion => EnemyEffects.None, // Damage-triggered powers.
                    MonsterHexKind.Queen => EnemyEffects.Queen,
                    MonsterHexKind.GoldenSpatula => EnemyEffects.GoldenSpatula,
                    MonsterHexKind.ProteinShake => EnemyEffects.ProteinShake,
                    MonsterHexKind.PhrogParasite => EnemyEffects.PhrogParasite,
                    MonsterHexKind.PhantasmalGardener => EnemyEffects.PhantasmalGardener,
                    MonsterHexKind.Myte => EnemyEffects.Myte,
                    MonsterHexKind.ArcanePunch => EnemyEffects.InfestedPrism,
                    MonsterHexKind.CorruptHeart => EnemyEffects.CorruptHeart,
                    MonsterHexKind.HandOfBaron => EnemyEffects.HandOfBaron,
                    MonsterHexKind.ReforgedHelmet => EnemyEffects.ReforgedHelmet,
                    MonsterHexKind.MasterOfDuality => EnemyEffects.None, // Captured as temporary stat losses.
                    MonsterHexKind.Overflow => EnemyEffects.None, // Enemy damage and Block; player max energy.
                    MonsterHexKind.GlassCannon => EnemyEffects.None, // Captured as damage scaling and a healing cap.
                    MonsterHexKind.AstralBody => EnemyEffects.AstralBody,
                    MonsterHexKind.FossilStalker => EnemyEffects.FossilStalker,
                    MonsterHexKind.TestSubject => EnemyEffects.TestSubject,
                    MonsterHexKind.NearDeathFeast => EnemyEffects.NearDeathFeast,
                    MonsterHexKind.IInspect => EnemyEffects.ILookClosely,
                    MonsterHexKind.SpinyToad => EnemyEffects.SpinyToad,
                    MonsterHexKind.AncientStatue => EnemyEffects.AncientStatue,
                    MonsterHexKind.CeremonialBeast => EnemyEffects.CeremonialBeast,
                    MonsterHexKind.Tormentor => EnemyEffects.Tormentor,
                    MonsterHexKind.CorruptedBranch => EnemyEffects.CorruptedBranch,
                    MonsterHexKind.Porcupine => EnemyEffects.Porcupine,
                    MonsterHexKind.MiserableFate => EnemyEffects.MiserableFate,
                    MonsterHexKind.Enlightenment => EnemyEffects.Enlightenment,
                    MonsterHexKind.SingularityAI => EnemyEffects.SingularityAI,
                    // Native setup applies vanilla Territorial before the first solver root.
                    MonsterHexKind.Byrdonis => EnemyEffects.Byrdonis,
                    MonsterHexKind.BrutalForce => EnemyEffects.BrutalForce,
                    MonsterHexKind.Repulsor => EnemyEffects.Repulsor,
                    _ => throw Unsupported($"enemy Hex {hex}"),
                };
            }

            var activeHexes = modifier.GetActiveMonsterHexes();
            if (activeHexes.Contains(MonsterHexKind.Doomsday))
                powers = powers with { EnemyDoomsday = new HextechEnemyHexContext(modifier).TierValue(MonsterHexKind.Doomsday, 1, 1, 2) };
            if (activeHexes.Contains(MonsterHexKind.TwilightVeil))
                powers = powers with { EnemyTwilightVeil = true };
            if (activeHexes.Contains(MonsterHexKind.PunchConstruct))
                powers = powers with { PunchConstructMoves = [] };
            if (activeHexes.Contains(MonsterHexKind.MechaKnight))
                powers = powers with { MechaKnightMoves = [] };
            if (activeHexes.Contains(MonsterHexKind.AttackDefenseUnity))
                powers = powers with { UnityAttackMoves = [] };
            if (activeHexes.Contains(MonsterHexKind.LightEmUp))
                powers = powers with { EnemyLightEmUp = true };
            if (activeHexes.Contains(MonsterHexKind.SpeedDemon))
            {
                var speedDemon = new HextechEnemyHexContext(modifier);
                powers = powers with { SpeedDemonBlockPercent = speedDemon.TierValue(MonsterHexKind.SpeedDemon, 0.05m, 0.10m, 0.15m) };
            }
            if (activeHexes.Contains(MonsterHexKind.MadScientist))
            {
                var entomancer = new HextechEnemyHexContext(modifier);
                powers = powers with { EntomancerHpMultiplier = 1m - entomancer.TierValue(MonsterHexKind.MadScientist, 0.30m, 0.15m, 0m) };
            }
            if (activeHexes.Contains(MonsterHexKind.FeyMagic))
                powers = powers with { EnemyFeyMagic = true };

            if ((effects & EnemyEffects.Judicator) != 0)
                judicatorBonus = new HextechEnemyHexContext(modifier).TierValue(MonsterHexKind.Judicator, 0.10m, 0.20m, 0.30m);
            var context = new HextechEnemyHexContext(modifier);
            if (activeHexes.Contains(MonsterHexKind.RecycleBin) && owner.GetRelic<RecycleBinRune>() == null)
                powers = powers with { EnemyRecycleBin = true };
            if (activeHexes.Contains(MonsterHexKind.ClownCollege))
                powers = powers with { EnemyClownCollege = true };
            if (activeHexes.Contains(MonsterHexKind.DawnbringersResolve))
                powers = powers with { DawnRegenPercent = context.TierValue(MonsterHexKind.DawnbringersResolve, 0.08m, 0.10m, 0.12m) };
            if (activeHexes.Contains(MonsterHexKind.DuffsVintage))
                powers = powers with { EnemyDuffsVintageThreshold = context.TierValue(MonsterHexKind.DuffsVintage, 1, 2, 3) };
            if (activeHexes.Contains(MonsterHexKind.Upgrade))
                powers = powers with { EnemyApotheosis = true };
            if (activeHexes.Contains(MonsterHexKind.SolidTime))
                powers = powers with { EnemySolidTimeAmount = context.TierValue(MonsterHexKind.SolidTime, 2, 4, 6) };
            if (activeHexes.Contains(MonsterHexKind.Chomper)
                && ChomperEnemyHex.GetDazedCount(context) is > 0 and var dazed)
                powers = powers with { ChomperDazed = dazed, ChomperMoves = [] };
            if (activeHexes.Contains(MonsterHexKind.SoulFysh))
                powers = powers with { SoulFyshBeckons = context.TierValue(MonsterHexKind.SoulFysh, 1, 2, 3) };
            if (activeHexes.Contains(MonsterHexKind.CourageOfColossus))
                powers = powers with { CourageTier = context.GetStrengthTier(MonsterHexKind.CourageOfColossus) };
            if ((effects & EnemyEffects.MiserableFate) != 0)
                powers = powers with { MiserableFateDivisor = context.TierValue(MonsterHexKind.MiserableFate, 4, 3, 2) };
            if ((effects & EnemyEffects.SingularityAI) != 0
                && context.TierValue(MonsterHexKind.SingularityAI, 0, 1, 2) is > 0 and var statusCount)
                powers = powers with { SingularityAI = CaptureSingularityAI(owner, statusCount) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.ThievingHopper) && modifier.RunState is { } hopperRun)
                powers = powers with { Hopper = new([hopperRun.Rng.StringSeed, "|act:", hopperRun.CurrentActIndex.ToString(),
                    "|floor:", hopperRun.TotalFloor.ToString()], state.Enemies
                    .Where(enemy => enemy.Monster?.NextMove?.Intents.Any(intent => intent is ThievingHopperTheftIntent) == true)
                    .Select(enemy => enemy.CombatId!.Value).ToHashSet()) };
            powers = powers with
            {
                EnemyShrinkRay = modifier.HasActiveMonsterHex(MonsterHexKind.ShrinkRay),
                EnemyCorrosion = modifier.HasActiveMonsterHex(MonsterHexKind.Corrosion),
                EnemyFirebrand = modifier.HasActiveMonsterHex(MonsterHexKind.Firebrand),
                EnemyOminousPact = modifier.HasActiveMonsterHex(MonsterHexKind.OminousPact),
                EnemySoulEater = activeHexes.Contains(MonsterHexKind.SoulEater) ? CaptureEnemySoulEater(state) : null,
            };
            if (activeHexes.Contains(MonsterHexKind.DeathHarvest))
                powers = powers with { EnemyVampirismFraction = context.TierValue(MonsterHexKind.DeathHarvest, 0.50m, 0.75m, 1.00m) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Bloodthirst))
                powers = powers with { EnemyBloodthirstFraction = context.TierValue(MonsterHexKind.Bloodthirst, 0.20m, 0.35m, 0.50m) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.DevilsDance))
                powers = powers with { DevilsDanceHealPercent = context.TierValue(MonsterHexKind.DevilsDance, 0.06m, 0.08m, 0.10m) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.DeathWarrant))
                powers = powers with { EnemyDeathWarrant = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.BadTaste))
                powers = powers with { EnemyBadTaste = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.ChargeUp))
                powers = powers with { EnemyChargeUp = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.SpinToWin) && owner.GetRelic<SpinToWinRune>() == null)
                powers = powers with { EnemySpinToWin = true };
            powers = powers with
            {
                EnemyOwl = modifier.HasActiveMonsterHex(MonsterHexKind.OwlMagistrate),
                EnemyGlobeHead = modifier.HasActiveMonsterHex(MonsterHexKind.GlobeHead),
            };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.DualWield))
                powers = powers with { EnemyDualWield = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.LivingFog))
                powers = powers with { LivingFogSkills = HextechCombatProcTracker.GetPlayerRuneProcsThisTurn(
                    modifier.CombatTracking, owner, LivingFogEnemyHex.ProcKey) };
            powers = powers with
            {
                EnemyBlueCandleMedkit = modifier.HasActiveMonsterHex(MonsterHexKind.BlueCandleMedkit),
                EnemySkulkingColony = modifier.HasActiveMonsterHex(MonsterHexKind.SkulkingColony),
            };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Loop))
                powers = powers with { EnemyLoopDrawReduction = context.TierValue(MonsterHexKind.Loop, 0, 1, 1) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.AncientWine))
                powers = powers with { EnemyAncientWineHeal = context.TierValue(MonsterHexKind.AncientWine, 0.01m, 0.02m, 0.03m) };
            bool mindToMatter = modifier.HasActiveMonsterHex(MonsterHexKind.MindToMatter);
            bool anthonyBias = modifier.HasActiveMonsterHex(MonsterHexKind.AnthonyBias);
            if (mindToMatter || anthonyBias)
                powers = powers with { MindToMatter = mindToMatter, EnemyAnthonyBias = anthonyBias, PermanentDeckCount = owner.Deck.Cards.Count };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.TankEngine))
                powers = powers with { TankEngine = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.SerpentsFang))
                powers = powers with { EnemySerpentsFang = context.TierValue(MonsterHexKind.SerpentsFang, 2, 3, 4) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.BackToBasics))
                powers = powers with
                {
                    EnemyBasicsLimit = context.TierValue(MonsterHexKind.BackToBasics, 12, 10, 8),
                    EnemyBasicsPlays = modifier.CombatTracking.BackToBasicsCardsPlayedThisTurn.GetValueOrDefault(owner.NetId),
                };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.VitalitySurge))
                powers = powers with { EnemyVitalitySurge = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.SwiftAndSafe))
            {
                int threshold = context.TierValue(MonsterHexKind.SwiftAndSafe, 15, 12, 10);
                var draws = modifier.CombatTracking.SwiftAndSafePlayerCardsDrawnThisCombat;
                int count = draws.TryGetValue(HextechEnemyDrawProgress.TeamCountKey, out int total) ? total : draws.Values.Sum();
                powers = powers with { EnemySwiftThreshold = threshold, EnemySwiftDraws = count % threshold };
            }
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Nightstalking))
            {
                var draws = modifier.CombatTracking.NightstalkingPlayerCardsDrawnThisCombat;
                int count = draws.TryGetValue(HextechEnemyDrawProgress.TeamCountKey, out int total) ? total : draws.Values.Sum();
                powers = powers with { NightstalkingDraws = count % NightstalkingEnemyHex.CardsPerSlippery };
            }
            if (modifier.HasActiveMonsterHex(MonsterHexKind.WarmogsSpirit))
            {
                int threshold = context.TierValue(MonsterHexKind.WarmogsSpirit, 8, 6, 4);
                var draws = modifier.CombatTracking.WarmogsSpiritPlayerCardsDrawnThisCombat;
                int count = draws.TryGetValue(HextechEnemyDrawProgress.TeamCountKey, out int total) ? total : draws.Values.Sum();
                powers = powers with { WarmogsThreshold = threshold, WarmogsDraws = count % threshold };
            }
            if (modifier.HasActiveMonsterHex(MonsterHexKind.TanksShield))
                powers = powers with { TanksShieldBlock = context.TierValue(MonsterHexKind.TanksShield, 1, 2, 3) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.MountainSoul))
                powers = powers with { MountainSoul = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.ScrollOfBiting))
                powers = powers with { ScrollOfBiting = true };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Aeonglass))
                powers = powers with { AeonglassWithers = context.TierValue(MonsterHexKind.Aeonglass, 0, 1, 1) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.UnmovableMountain))
                powers = powers with { MountainBlockPercent = context.TierValue(MonsterHexKind.UnmovableMountain, 0.06m, 0.08m, 0.10m) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.VineShambler))
                powers = powers with
                {
                    VineShamblerInterval = context.TierValue(MonsterHexKind.VineShambler, 4, 3, 2),
                    VineShamblerConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.VineShambler}:{state.RoundNumber}") > 0,
                };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.SlimedBerserker))
                powers = powers with
                {
                    SlimedBerserkerCards = context.TierValue(MonsterHexKind.SlimedBerserker, 5, 10, 15),
                    SlimedBerserkerConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.SlimedBerserker}:1") > 0,
                };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.LeafSlime))
                powers = powers with
                {
                    LeafSlimeInterval = context.TierValue(MonsterHexKind.LeafSlime, 3, 2, 1),
                    LeafSlimeConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.LeafSlime}:{state.RoundNumber}") > 0,
                };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Goliath))
                powers = powers with
                {
                    GoliathHpMultiplier = 1m + context.TierValue(MonsterHexKind.Goliath, 0.20m, 0.30m, 0.40m),
                    GoliathSustainMultiplier = 1m + context.TierValue(MonsterHexKind.Goliath, 0.15m, 0.20m, 0.25m),
                };
            if ((effects & EnemyEffects.Goldrend) != 0)
                powers = powers with { GoldrendDamageMultiplier = 1m + context.TierValue(MonsterHexKind.Goldrend, 0.05m, 0.10m, 0.15m) };
            if ((effects & EnemyEffects.Repulsor) != 0)
                powers = powers with { RepulsorSlippery = context.TierValue(MonsterHexKind.Repulsor, 1, 2, 3) };
            if ((effects & EnemyEffects.Porcupine) != 0)
                powers = powers with { PorcupineThorns = context.TierValue(MonsterHexKind.Porcupine, 1, 2, 3) };
            if ((effects & EnemyEffects.CorruptedBranch) != 0)
                powers = powers with { EnemyBranch = CaptureEnemyCorruptedBranch(modifier, owner) };
            if ((effects & EnemyEffects.CeremonialBeast) != 0)
                powers = powers with { CeremonialStrength = context.TierValue(MonsterHexKind.CeremonialBeast, 1, 2, 3) };
            if ((effects & EnemyEffects.SpinyToad) != 0)
                powers = powers with { ToadThorns = context.TierValue(MonsterHexKind.SpinyToad, 1, 3, 5) };
            if ((effects & EnemyEffects.AncientStatue) != 0)
                powers = powers with { StatueSlow = AncientStatueEnemyHex.ResolveCardSlowGain(context.GetStrengthTier(MonsterHexKind.AncientStatue)) };
            if ((effects & EnemyEffects.ILookClosely) != 0)
                powers = powers with
                {
                    InspectLimit = context.TierValue(MonsterHexKind.IInspect, 0, 1, 2),
                    InspectPrevented = context.Tracking.InspectExtraDrawsPreventedThisTurn.GetValueOrDefault(owner.NetId),
                };
            if ((effects & EnemyEffects.NearDeathFeast) != 0)
                powers = powers with { FeastTier = Math.Clamp(context.GetStrengthTier(MonsterHexKind.NearDeathFeast), 1, 3) };
            if ((effects & EnemyEffects.TestSubject) != 0)
                powers = powers with
                {
                    TestSubjectEnrage = context.TierValue(MonsterHexKind.TestSubject, 0, 0, 1),
                    TestSubjectPainfulStabs = context.TierValue(MonsterHexKind.TestSubject, 1, 2, 2),
                };
            powers = powers with { EnemyMasterOfDuality = modifier.HasActiveMonsterHex(MonsterHexKind.MasterOfDuality) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Overflow))
                powers = powers with { EnemyOverflowMultiplier = 1m + context.TierValue(MonsterHexKind.Overflow, 0.30m, 0.40m, 0.50m) };
            if (modifier.HasActiveMonsterHex(MonsterHexKind.GlassCannon))
                powers = powers with { GlassCannonDamage = 1m + context.TierValue(MonsterHexKind.GlassCannon, 0.30m, 0.40m, 0.50m) };
            if ((effects & EnemyEffects.AstralBody) != 0)
                powers = powers with { AstralHpMultiplier = 1m + context.TierValue(MonsterHexKind.AstralBody, 0.20m, 0.30m, 0.40m) };
            if ((effects & EnemyEffects.FossilStalker) != 0)
                powers = powers with { FossilSuck = FossilStalkerEnemyHex.ResolveSuckAmount(context.GetStrengthTier(MonsterHexKind.FossilStalker)) };
            if ((effects & EnemyEffects.HandOfBaron) != 0)
                powers = powers with { BaronDamageMultiplier = 1m + context.TierValue(MonsterHexKind.HandOfBaron, 0.10m, 0.20m, 0.30m) };
            if ((effects & EnemyEffects.CorruptHeart) != 0)
                powers = powers with { CorruptHeartDamage = context.TierValue(MonsterHexKind.CorruptHeart, 1, 1, 2) };
            if ((effects & EnemyEffects.PhantasmalGardener) != 0)
                powers = powers with { GardenerPercent = context.TierValue(MonsterHexKind.PhantasmalGardener, 8, 10, 12) };
            if ((effects & EnemyEffects.Myte) != 0)
                powers = powers with { MyteCards = context.TierValue(MonsterHexKind.Myte, 0, 1, 2) };
            // Hextech redirects the Colony's healing even when Protein Shake is inactive.
            if (state.Enemies.Any(enemy => enemy.Monster is MegaCrit.Sts2.Core.Models.Monsters.SkulkingColony))
                powers = powers with { ProteinShakeDelayed = new(modifier.CombatTracking.DelayedEnemyHealingBlock) };
            if ((effects & EnemyEffects.GoldenSpatula) != 0)
                powers = powers with { GoldenSpatulaMultiplier =
                    1m + context.TierValue(MonsterHexKind.GoldenSpatula, 0.25m, 0.30m, 0.45m) };
            if ((effects & EnemyEffects.Queen) != 0)
                powers = powers with
                {
                    QueenConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.Queen}:{state.RoundNumber}") > 0,
                };
            if ((effects & EnemyEffects.Archmage) != 0)
            {
                var run = modifier.ActiveRunState ?? throw Unsupported("Archmage has no captured run seed");
                powers = powers with
                {
                    Archmage = new ArchmageEffect(
                        [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()],
                        HextechStableRandom.PlayerKey(owner),
                        HextechCombatProcTracker.GetPlayerRuneProcsInCombat(modifier.CombatTracking, owner, nameof(ArchmageEnemyHex))),
                };
            }
            if ((effects & EnemyEffects.DivineIntervention) != 0)
                powers = powers with
                {
                    DivineConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.DivineIntervention}:{state.RoundNumber}") > 0,
                };
            if ((effects & EnemyEffects.LagavulinMatriarch) != 0)
                powers = powers with
                {
                    MatriarchInterval = context.TierValue(MonsterHexKind.LagavulinMatriarch, 3, 2, 1),
                    MatriarchConsumed = HextechCombatProcTracker.GetGlobalProcsInCombat(modifier.CombatTracking,
                        $"round-once:{MonsterHexKind.LagavulinMatriarch}:{state.RoundNumber}") > 0,
                };
            int hungerLimit = (effects & EnemyEffects.EightPennyGate) != 0
                ? context.TierValue(MonsterHexKind.EightPennyGate, 0, 1, 2) : 0;
            if (hungerLimit > 0)
            {
                var finished = CombatManager.Instance.History.CardPlaysFinished
                    .Where(entry => entry.HappenedThisTurn(state)).Select(entry => entry.CardPlay);
                powers = powers with { HungerLimit = hungerLimit,
                    HungerCount = Math.Min(hungerLimit, EightPennyGateEnemyHex.CountEarlierCountedPlays(finished, state.Players[0])) };
            }
            if ((effects & EnemyEffects.FanTheHammer) != 0)
            {
                var run = modifier.ActiveRunState ?? throw Unsupported("Fan the Hammer has no captured run seed");
                powers = powers with { EnemyFan = new EnemyFanEffect(
                    context.TierValue(MonsterHexKind.FanTheHammer, 10, 20, 30),
                    run.Rng.StringSeed, run.CurrentActIndex, run.TotalFloor) };
            }
            if ((effects & EnemyEffects.IGrip) != 0)
                powers = powers with { GripThreshold = context.TierValue(MonsterHexKind.IGrip, 4, 3, 2) };
            if ((effects & EnemyEffects.Inklet) != 0)
                powers = powers with { InkletStacks = context.TierValue(MonsterHexKind.Inklet, 1, 2, 3) };
            if ((effects & EnemyEffects.FinalForm) != 0)
                powers = powers with { FinalFormTier = context.GetStrengthTier(MonsterHexKind.FinalForm) };
            if ((effects & EnemyEffects.Cerberus) != 0)
                powers = powers with { CerberusVigor = context.TierValue(MonsterHexKind.Cerberus, 2, 3, 4) };
            if ((effects & EnemyEffects.ProtectiveVeil) != 0)
                powers = powers with { VeilStacks = context.TierValue(MonsterHexKind.ProtectiveVeil, 1, 2, 3) };
            if ((effects & EnemyEffects.MindOverMatter) != 0)
                mindCost = context.TierValue(MonsterHexKind.MindOverMatter, 1, 2, 3);
            if ((effects & EnemyEffects.MikaelsBlessing) != 0)
                mikaelLimit = context.TierValue(MonsterHexKind.MikaelsBlessing, 1, 2, 3);
            if ((effects & EnemyEffects.HailToTheKing) != 0)
                kingSustainPercent = context.TierValue(MonsterHexKind.HailToTheKing, 0.03m, 0.05m, 0.08m);
            if ((effects & EnemyEffects.JeweledGauntlet) != 0)
            {
                var run = modifier.ActiveRunState
                    ?? throw Unsupported("Jeweled Gauntlet has no captured run seed");
                jeweledGauntlet = new JeweledGauntletEffect(
                    context.TierValue(MonsterHexKind.JeweledGauntlet, 10, 20, 30),
                    run.Rng.StringSeed, run.CurrentActIndex, run.TotalFloor);
            }
            if ((effects & EnemyEffects.OmniDragonSoul) != 0)
            {
                var run = modifier.ActiveRunState
                    ?? throw Unsupported("Omni Dragon Soul has no captured run seed");
                omniDragonSoul = new OmniDragonSoulEffect(
                    context.TierValue(MonsterHexKind.OmniDragonSoul, 0, 1, 2),
                    run.Rng.StringSeed, run.CurrentActIndex, run.TotalFloor);
            }
            if (modifier.HasActiveMonsterHex(MonsterHexKind.Stats))
                statsMultiplier *= EnemyAttributeBoostValues.GetMultiplier(MonsterHexKind.Stats, context);
            if ((effects & EnemyEffects.StatsOnStats) != 0)
                statsMultiplier *= EnemyAttributeBoostValues.GetMultiplier(MonsterHexKind.StatsOnStats, context);
            if ((effects & EnemyEffects.TungstenRod) != 0)
                powers = powers with { TungstenRodReduction = context.TierValue(MonsterHexKind.TungstenRod, 1, 2, 3) };
            if ((effects & EnemyEffects.StatsOnStatsOnStats) != 0)
                statsMultiplier *= EnemyAttributeBoostValues.GetMultiplier(MonsterHexKind.StatsOnStatsOnStats, context);
        }

        SwiftAndSafeEffect? swift = null;
        decimal playerDamageMultiplier = 1m;
        int heavyHitters = 0;
        string? tapDanceEntry = null;
        string? forgottenSoulEntry = null;
        FanTheHammerEffect? fanTheHammer = null;
        InfiniteLoopEffect? infiniteLoop = null;
        ExplosionArtEffect? explosionArt = null;
        BlockForgeEffect? blockForge = null;
        string? summonForthEntry = null;
        List<StarsForgeEffect> starsForges = [];
        List<decimal> boneGuardMultipliers = [];
        foreach (RelicModel relic in state.Players[0].Relics)
        {
            if (relic.IsMelted)
                continue;

            switch (relic)
            {
                case UnsealedThroneRune throne:
                    powers = powers with { UnsealedThrone = CaptureUnsealedThrone(throne, powers.UnsealedThrone) };
                    break;
                case ArcanePunchRune punch:
                    var arcanePunch = CaptureArcanePunch(punch);
                    if (powers.ArcanePunch is { } existingPunch && existingPunch != arcanePunch)
                        throw Unsupported("Arcane Punch copies have different values");
                    powers = powers with { ArcanePunch = arcanePunch };
                    break;
                case RekindleRune rekindle:
                    var rekindleEffect = CaptureRekindle(rekindle);
                    if (powers.Rekindle is { } existingRekindle && existingRekindle != rekindleEffect)
                        throw Unsupported("Rekindle copies have different values");
                    powers = powers with { Rekindle = rekindleEffect };
                    break;
                case RelicModel sponsorRelic when IsSponsorOpeningOrRewardRelic(sponsorRelic):
                    ValidateSponsorPackBinary(sponsorRelic);
                    break;
                case RelicModel automatonContract when IsAutomatonContract(automatonContract):
                    ValidateSponsorPackBinary(automatonContract);
                    powers = powers with
                    {
                        AutomatonContractEntry = relic.Id.Entry,
                        AutomatonConvertsOrbs = HasAutomatonOrbConversion(automatonContract),
                    };
                    break;
                case RelicModel hunter when IsHunterContract(hunter):
                    ValidateSponsorPackBinary(hunter);
                    powers = powers with { HunterContractEntry = hunter.Id.Entry };
                    break;
                case RelicModel contract when IsNecrobinderContract(contract):
                    ValidateSponsorPackBinary(contract);
                    powers = powers with { NecrobinderContractEntry = relic.Id.Entry };
                    break;
                case HextechForgeBase forge when forge is StarsForge or SilverStarsForge:
                    if (!forge.IsAvailableForPlayer(state.Players[0]))
                        break;
                    decimal stars = forge.DynamicVars.Stars.BaseValue * Math.Max(1, forge.SavedStackCount);
                    if (stars != decimal.Truncate(stars) || stars is < 0m or > int.MaxValue)
                        throw Unsupported("Stars Forger uses an unsupported Stars amount");
                    var starsEffect = new StarsForgeEffect(forge.Id.Entry, (int)stars,
                        forge is SilverStarsForge ? HotHookMask.AfterSideTurnStart : HotHookMask.AfterPlayerTurnStartEarly);
                    int starsIndex = starsForges.FindIndex(effect => effect.Entry == starsEffect.Entry);
                    if (starsIndex < 0)
                        starsForges.Add(starsEffect);
                    else if (starsForges[starsIndex] != starsEffect)
                        throw Unsupported("Stars Forger copies have different Stars amounts");
                    break;
                case BoneGuardRune:
                    boneGuardMultipliers.Add(relic.DynamicVars["BlockMultiplier"].BaseValue);
                    break;
                case CorruptedBranchRune:
                    if (powers.CorruptedBranch == null)
                        powers = powers with { CorruptedBranch = CaptureCorruptedBranch(state.Players[0], relic) };
                    break;
                case UltimateRefreshRune:
                    powers = powers with { UltimateRefreshEntry = relic.Id.Entry };
                    break;
                case ImmortalBoneRune bone:
                    decimal boneHealFraction = bone.DynamicVars["HealPercent"].BaseValue / 100m;
                    if (powers.ImmortalBoneEntry != null && powers.ImmortalBoneHealFraction != boneHealFraction)
                        throw Unsupported("Immortal Bone copies have different heal percentages");
                    powers = powers with { ImmortalBoneEntry = bone.Id.Entry, ImmortalBoneHealFraction = boneHealFraction };
                    break;
                case MasterOfDualityRune:
                    powers = powers with { MasterOfDualityEntry = relic.Id.Entry };
                    break;
                case PartingShotRune partingShot when !partingShot.IsMelted && HextechPlayerContextHelper.IsFoolPlayer(owner):
                    powers = powers with { PartingShot = CapturePartingShot(owner, partingShot) };
                    break;
                case CircleOfDeathRune:
                    var circleRun = (MegaCrit.Sts2.Core.Runs.RunState)owner.RunState;
                    powers = powers with { CircleOfDeath = new CircleOfDeathEffect(relic.Id.Entry,
                        [circleRun.Rng.StringSeed, "|act:", circleRun.CurrentActIndex.ToString(), "|floor:", circleRun.TotalFloor.ToString()],
                        HextechStableRandom.PlayerKey(owner)) };
                    break;
                case BackToBasicsRune:
                    playerDamageMultiplier *= BackToBasicsMultiplier;
                    powers = powers with { BackToBasics = true };
                    break;
                case ManipulateRealityRune:
                    powers = powers with { PlayerManipulateRealityEntry = relic.Id.Entry };
                    break;
                case MiseryRune misery:
                    powers = powers with { Misery = new(relic.Id.Entry, CaptureSingularityAI(owner, 1),
                        misery.DynamicVars.Strength.IntValue, misery.DynamicVars.Dexterity.IntValue) };
                    break;
                case MiseryUpgradeRune:
                    powers = powers with { MiseryRuneEntry = relic.Id.Entry };
                    break;
                case RoyaltiesUpgradeRune:
                    powers = powers with { RoyaltiesUpgradeEntry = relic.Id.Entry };
                    break;
                case CorpseExplosionRune:
                    powers = powers with { CorpseExplosionEntry = relic.Id.Entry };
                    break;
                case ShrinkRayRune:
                    decimal shrink = relic.DynamicVars["ShrinkPower"].BaseValue;
                    if (shrink != decimal.Truncate(shrink) || shrink is < 0m or > int.MaxValue)
                        throw Unsupported("Shrink Ray uses an unsupported Shrink amount");
                    if (powers.ShrinkRayEntry != null && powers.ShrinkRayAmount != shrink)
                        throw Unsupported("Shrink Ray copies have different Shrink amounts");
                    powers = powers with { ShrinkRayEntry = relic.Id.Entry, ShrinkRayAmount = (int)shrink };
                    break;
                case OminousPactRune:
                    powers = powers with { OminousPactEntry = relic.Id.Entry };
                    break;
                case FuriousGlareRune:
                    decimal strengthPerStack = relic.DynamicVars.Strength.BaseValue;
                    if (powers.FuriousGlareEntry != null && powers.FuriousGlareStrength != strengthPerStack)
                        throw Unsupported("Furious Glare copies have different Strength amounts");
                    powers = powers with { FuriousGlareEntry = relic.Id.Entry, FuriousGlareStrength = strengthPerStack };
                    break;
                case MixedFeelingsRune when HextechPlayerContextHelper.IsFoolPlayer(owner):
                    powers = powers with { MixedFeelingsEntry = relic.Id.Entry,
                        MixedFeelingsJoyCount = relic.DynamicVars["Cards"].IntValue };
                    break;
                case TarotClothRune when HextechPlayerContextHelper.IsFoolPlayer(state.Players[0]):
                    int tarotReplays = relic.DynamicVars["Replays"].IntValue;
                    if (tarotReplays is < 0 or > short.MaxValue)
                        throw Unsupported("Tarot Cloth uses an unsupported replay count");
                    if (powers.TarotCloth != null && powers.TarotCloth.Replays != tarotReplays)
                        throw Unsupported("Tarot Cloth copies have different replay counts");
                    powers = powers with { TarotCloth = new TarotClothEffect(relic.Id.Entry, tarotReplays,
                        ModelDb.AllCards.Where(HextechTarotCardGeneration.IsTarotCard)
                            .Select(card => card.Id.Entry).ToHashSet(StringComparer.Ordinal)) };
                    break;
                case ColorDiscoveryRune discovery:
                    var colorDiscovery = CaptureColorDiscovery(owner, discovery);
                    if (powers.ColorDiscovery is { } priorDiscovery && !priorDiscovery.Options.SequenceEqual(colorDiscovery.Options))
                        throw Unsupported("Color Discovery copies have different option pools");
                    powers = powers with { ColorDiscovery = colorDiscovery };
                    break;
                case ScaredStiffRune scared:
                    var run = (MegaCrit.Sts2.Core.Runs.RunState)owner.RunState;
                    powers = powers with { ScaredStiff = new(scared.Id.Entry, HextechStableRandom.PlayerKey(owner),
                        [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]) };
                    break;
                case LifeFlowRune flow:
                    decimal healFraction = flow.DynamicVars["HealPercent"].BaseValue;
                    if (powers.LifeFlow is { } existingFlow && existingFlow.HealFraction != healFraction)
                        throw Unsupported("Life Flow copies have different healing percentages");
                    powers = powers with { LifeFlow = new(flow.Id.Entry, healFraction) };
                    break;
                case BorrowedTimeUpgradeRune:
                    powers = powers with { BorrowedTimeUpgradeEntry = relic.Id.Entry };
                    break;
                case HangUpgradeRune:
                    powers = powers with { HangUpgrade = true };
                    break;
                case PactsEndUpgradeRune pactsEnd:
                    decimal damagePerExhaust = pactsEnd.DynamicVars["DamagePerExhaust"].BaseValue;
                    if (powers.PactsEndUpgrade is { } existingPactsEnd && existingPactsEnd.DamagePerExhaust != damagePerExhaust)
                        throw Unsupported("Upgrade: Pact's End copies have different damage bonuses");
                    powers = powers with { PactsEndUpgrade = new(pactsEnd.Id.Entry, damagePerExhaust) };
                    break;
                case GiantSlayerRune slayer:
                    var giantSlayer = CaptureGiantSlayer(slayer);
                    if (powers.PlayerGiantSlayer is { } priorSlayer && priorSlayer with { Copies = 1 } != giantSlayer)
                        throw Unsupported("Giant Slayer copies have different modifiers");
                    powers = powers with { PlayerGiantSlayer = giantSlayer with { Copies = (powers.PlayerGiantSlayer?.Copies ?? 0) + 1 } };
                    break;
                case BloodthirstRune bloodthirst:
                    decimal fraction = bloodthirst.DynamicVars["HealPercent"].BaseValue / 100m;
                    if (powers.PlayerBloodthirstEntry != null && powers.PlayerBloodthirstFraction != fraction)
                        throw Unsupported("Bloodthirst copies have different healing percentages");
                    powers = powers with { PlayerBloodthirstEntry = bloodthirst.Id.Entry, PlayerBloodthirstFraction = fraction };
                    break;
                case HappyAccidentRune accident:
                    var happyAccident = CaptureHappyAccident(owner, accident);
                    if (powers.HappyAccident is { } existingAccident && existingAccident.OrbsPerStatus != happyAccident.OrbsPerStatus)
                        throw Unsupported("Happy Accident copies have different orb counts");
                    powers = powers with { HappyAccident = happyAccident };
                    break;
                case OrbSymbiosisRune symbiosis:
                    int copies = symbiosis.DynamicVars["OrbCount"].IntValue;
                    if (powers.OrbSymbiosis is { } existingSymbiosis && existingSymbiosis.Copies != copies)
                        throw Unsupported("Orb Symbiosis copies have different orb counts");
                    powers = powers with { OrbSymbiosis = new(symbiosis.Id.Entry, copies) };
                    break;
                case VoltaicUpgradeRune:
                    powers = powers with { VoltaicHistory = CaptureVoltaicHistory(state.Players[0]) };
                    break;
                case DrawYourSwordRune sword when HextechPlayerContextHelper.IsDefectPlayer(owner)
                    && ReferenceEquals(owner.GetRelic<DrawYourSwordRune>(), sword):
                    powers = powers with
                    {
                        SwordEvokeFocus = sword.DynamicVars["FocusPower"].IntValue,
                        SwordConvertsFocus = owner.GetRelic<DexterityStrengthToFocusRune>() == null,
                    };
                    break;
                case HastyScribbleRune:
                    powers = powers with { HastyScribbleHandLimit = CardPile.MaxCardsInHand };
                    break;
                case PrecisionCognitionRune:
                    powers = powers with { PrecisionEntry = relic.Id.Entry, PrecisionFocus = relic.DynamicVars["FocusPower"].IntValue };
                    break;
                case CoreOverloadRune when HextechPlayerContextHelper.IsDefectPlayer(state.Players[0]):
                    decimal focus = relic.DynamicVars["FocusPower"].BaseValue;
                    if (focus != decimal.Truncate(focus) || focus is < short.MinValue or > short.MaxValue)
                        throw Unsupported("Core Overload uses an unsupported Focus amount");
                    if (powers.CoreOverloadEntry != null && powers.CoreOverloadFocus != focus)
                        throw Unsupported("Core Overload copies have different Focus amounts");
                    powers = powers with { CoreOverloadEntry = relic.Id.Entry, CoreOverloadFocus = (int)focus };
                    break;
                case CantTouchThisRune:
                    decimal buffer = relic.DynamicVars["BufferPower"].BaseValue;
                    if (buffer != decimal.Truncate(buffer) || buffer is < 0m or > short.MaxValue)
                        throw Unsupported("Can't Touch This uses an unsupported Buffer amount");
                    var cantTouchThis = new CantTouchThisEffect(relic.Id.Entry,
                        relic.DynamicVars["MinCost"].BaseValue, (int)buffer);
                    if (powers.CantTouchThis != null && powers.CantTouchThis != cantTouchThis)
                        throw Unsupported("Can't Touch This copies have different values");
                    powers = powers with { CantTouchThis = cantTouchThis };
                    break;
                case SummonForthRune:
                    summonForthEntry = relic.Id.Entry;
                    break;
                case BlockForge forge:
                    decimal block = forge.DynamicVars.Block.BaseValue * Math.Max(1, forge.SavedStackCount);
                    if (block != decimal.Truncate(block) || block is < 0m or > int.MaxValue)
                        throw Unsupported("Block Forger uses an unsupported Block amount");
                    var forgeEffect = new BlockForgeEffect(forge.Id.Entry, (int)block);
                    if (blockForge != null && blockForge != forgeEffect)
                        throw Unsupported("Block Forger copies have different Block amounts");
                    blockForge = forgeEffect;
                    break;
                case ReforgedHelmetRune:
                    powers = powers with { PlayerReforgedHelmetCount = powers.PlayerReforgedHelmetCount + 1 };
                    break;
                case TanksShieldRune shield:
                    decimal shieldBlock = shield.DynamicVars.Block.BaseValue;
                    if (shieldBlock != decimal.Truncate(shieldBlock) || shieldBlock is < 0 or > int.MaxValue)
                        throw Unsupported("Tanks' Shield uses an unsupported Block amount");
                    if (powers.PlayerTanksShieldEntry != null && powers.PlayerTanksShieldBlock != shieldBlock)
                        throw Unsupported("Tanks' Shield copies have different Block amounts");
                    powers = powers with { PlayerTanksShieldEntry = shield.Id.Entry, PlayerTanksShieldBlock = (int)shieldBlock };
                    break;
                case GoldrendRune goldrend:
                    powers = powers with { PlayerGoldrendEntry = relic.Id.Entry, GoldrendPerHit = goldrend.DynamicVars["CountPerHit"].IntValue };
                    break;
                case BashUpgradeRune:
                    powers = powers with { BashUpgradeEntry = relic.Id.Entry };
                    break;
                case GroundedRune:
                    powers = powers with { GroundedEntry = relic.Id.Entry };
                    break;
                case HeldShotRune heldShot when HextechPlayerContextHelper.IsFoolPlayer(owner):
                    decimal heldShotBlock = heldShot.DynamicVars.Block.BaseValue;
                    if (heldShotBlock != decimal.Truncate(heldShotBlock) || heldShotBlock is < 0 or > int.MaxValue)
                        throw Unsupported("Held Shot uses an unsupported Block amount");
                    if (powers.HeldShotEntry != null && powers.HeldShotBlock != heldShotBlock)
                        throw Unsupported("Held Shot copies have different Block amounts");
                    powers = powers with { HeldShotEntry = heldShot.Id.Entry, HeldShotBlock = (int)heldShotBlock };
                    break;
                case BlankCheckRune blankCheck:
                    powers = powers with { BlankCheck = CaptureBlankCheck(owner, blankCheck) };
                    break;
                case SingularityAIRune singularityRune:
                    powers = powers with { PlayerSingularityAI = CapturePlayerSingularityAI(owner, singularityRune) };
                    break;
                case MindOverMatterRune:
                    var generation = CaptureCorruptedBranch(owner, relic);
                    powers = powers with { PlayerMindOverMatter = new MindOverMatterEffect(generation.Entry, generation.PlayerKey,
                        generation.HashPrefix, generation.Pool, HextechStableRandom.CardPileKey(generation.Pool)) };
                    break;
                case GalacticGiftRune gift:
                    powers = powers with { GalacticGift = new GalacticGiftEffect(gift.Id.Entry,
                        gift.DynamicVars["StarsSpent"].IntValue, gift.DynamicVars.Stars.IntValue, gift.SavedStarsSpentThisCombat) };
                    break;
                case RallyingCallRune:
                    powers = powers with { RallyingCallEntry = relic.Id.Entry };
                    break;
                case VenerateUpgradeRune:
                    powers = powers with { VenerateUpgradeEntry = relic.Id.Entry };
                    break;
                case DuffsVintageRune vintage:
                    powers = powers with { DuffsVintageEntry = vintage.Id.Entry,
                        DuffsVintageReduction = vintage.DynamicVars["CostReduction"].IntValue };
                    break;
                case BodyguardUpgradeRune when HextechPlayerContextHelper.IsNecrobinderPlayer(owner):
                    powers = powers with { BodyguardUpgradeEntry = relic.Id.Entry };
                    break;
                case HittingStrideRune when HextechPlayerContextHelper.IsFoolPlayer(owner):
                    powers = powers with { HittingStrideEntry = relic.Id.Entry };
                    break;
                case DeadeyeRune deadeye when HextechPlayerContextHelper.IsFoolPlayer(owner):
                    powers = powers with { DeadeyeAimBonus = powers.DeadeyeAimBonus + deadeye.DynamicVars["AimMultiplier"].BaseValue - 1m };
                    break;
                case TauntRune taunt:
                    decimal tauntDraw = taunt.DynamicVars.Cards.BaseValue;
                    if (tauntDraw != decimal.Truncate(tauntDraw) || tauntDraw is < 0m or > int.MaxValue)
                        throw Unsupported("Taunt uses an unsupported draw amount");
                    if (powers.TauntEntry != null && powers.TauntDraw != tauntDraw)
                        throw Unsupported("Taunt copies have different draw amounts");
                    powers = powers with { TauntEntry = taunt.Id.Entry, TauntDraw = (int)tauntDraw };
                    break;
                case BrandUpgradeRune brand:
                    decimal brandPercent = brand.DynamicVars["DamagePercentPerBrand"].BaseValue;
                    if (powers.BrandEntry != null && powers.BrandPercent != brandPercent)
                        throw Unsupported("Upgrade: Brand copies have different damage percentages");
                    powers = powers with { BrandEntry = brand.Id.Entry, BrandPercent = brandPercent };
                    break;
                case SoulUpgradeRune soul:
                    decimal soulEnergy = soul.DynamicVars.Energy.BaseValue;
                    if (soulEnergy != decimal.Truncate(soulEnergy) || soulEnergy is < 0m or > int.MaxValue)
                        throw Unsupported("Upgrade: Soul uses an unsupported Energy amount");
                    if (powers.SoulUpgradeEntry != null && powers.SoulUpgradeEnergy != soulEnergy)
                        throw Unsupported("Upgrade: Soul copies have different Energy amounts");
                    powers = powers with { SoulUpgradeEntry = soul.Id.Entry, SoulUpgradeEnergy = (int)soulEnergy };
                    break;
                case EurekaRune eureka:
                    int energy = checked((int)decimal.Floor(owner.Relics.Count / eureka.DynamicVars["RelicsNeeded"].BaseValue));
                    powers = powers with { EurekaEntry = eureka.Id.Entry, EurekaEnergy = energy };
                    break;
                case PreparedForge forge:
                    int extraDraw = checked((int)(forge.DynamicVars.Cards.BaseValue * Math.Max(1, forge.SavedStackCount)));
                    if (powers.PreparedForgeEntry != null && powers.PreparedForgeDraw != extraDraw)
                        throw Unsupported("Prepared Forger copies have different draw amounts");
                    powers = powers with { PreparedForgeEntry = forge.Id.Entry, PreparedForgeDraw = extraDraw };
                    break;
                case HextechForgeBase forge when (forge is SummonForge or NecrobinderForge) && forge.IsAvailableForPlayer(owner):
                    int summon = checked((int)(forge.DynamicVars.Summon.BaseValue * Math.Max(1, forge.SavedStackCount)));
                    var previousSummon = forge is NecrobinderForge ? powers.NecrobinderForge : powers.SummonForge;
                    if (previousSummon != null && previousSummon.Amount != summon)
                        throw Unsupported("Summon forger copies have different summon amounts");
                    var summonEffect = new SummonForgeEffect(forge.Id.Entry, summon);
                    powers = forge is NecrobinderForge
                        ? powers with { NecrobinderForge = summonEffect }
                        : powers with { SummonForge = summonEffect };
                    break;
                case VigorForge forge:
                    decimal vigor = forge.DynamicVars["VigorPower"].BaseValue * Math.Max(1, forge.SavedStackCount);
                    if (vigor != decimal.Truncate(vigor) || vigor is < 0m or > int.MaxValue)
                        throw Unsupported("Vigor Forger uses an unsupported Vigor amount");
                    if (powers.VigorForgeEntry != null && powers.VigorForgeAmount != vigor)
                        throw Unsupported("Vigor Forger copies have different Vigor amounts");
                    powers = powers with { VigorForgeEntry = forge.Id.Entry, VigorForgeAmount = (int)vigor };
                    break;
                case ExplosionArtRune:
                    var explosion = new ExplosionArtEffect(relic.Id.Entry, relic.DynamicVars["TurnStartCards"].IntValue);
                    if (explosionArt != null && explosionArt != explosion)
                        throw Unsupported("Explosion Art copies have different card counts");
                    explosionArt = explosion;
                    break;
                case EightPennyGateRune:
                    powers = powers with { PlayerEightPennyEntry = relic.Id.Entry,
                        PlayerEightPennyReplays = relic.DynamicVars["Replays"].IntValue };
                    break;
                case MyShiniesUpgradeRune:
                    powers = powers with { MyShiniesEntry = relic.Id.Entry };
                    break;
                case InfernalConduitRune:
                    powers = powers with { InfernalConduitEntry = relic.Id.Entry };
                    break;
                case BurningInterestRune:
                    int burn = relic.DynamicVars["HextechBurnPower"].IntValue;
                    int gold = relic.DynamicVars["CountPerDamage"].IntValue;
                    if (powers.BurnEntry != null)
                        throw Unsupported("multiple Burning Interest copies");
                    powers = powers with
                    {
                        BurnEntry = relic.Id.Entry,
                        BurnStacks = burn,
                        GoldPerDamage = gold,
                    };
                    break;
                case InfiniteLoopRune loop:
                    // Hextech owns the victory counter. Freeze the bonus for this combat.
                    decimal bonus = loop.ModifyMaxEnergy(state.Players[0], 0m) + (infiniteLoop?.Energy ?? 0);
                    if (bonus != decimal.Truncate(bonus) || bonus is < 0m or > int.MaxValue)
                        throw Unsupported("Infinite Loop uses an unsupported max energy bonus");
                    infiniteLoop = new InfiniteLoopEffect(loop.Id.Entry, (int)bonus);
                    break;
                case TapDanceRune:
                    tapDanceEntry = relic.Id.Entry;
                    break;
                case ForgottenSoulRune:
                    forgottenSoulEntry = relic.Id.Entry;
                    break;
                case DualWieldRune:
                    powers = powers with { PlayerDualWieldEntry = relic.Id.Entry };
                    playerDamageMultiplier *= 0.6m;
                    break;
                case HextechDamageCoefficientForgeBase attackForge:
                    playerDamageMultiplier *= HextechForgeCoefficientHelper.GetDamageMultiplier(owner, attackForge);
                    break;
                case MoreTheMerrierRune merrier:
                    decimal multiplier = 1m + owner.Relics.Count * merrier.DynamicVars["PercentPerRelic"].BaseValue / 100m;
                    playerDamageMultiplier *= multiplier;
                    powers = powers with
                    {
                        MoreTheMerrierBlock = powers.MoreTheMerrierBlock * multiplier,
                        MoreTheMerrierHeal = powers.MoreTheMerrierHeal ?? multiplier,
                    };
                    break;
                case GoldenSpatulaRune spatula:
                    playerDamageMultiplier *= spatula.SustainMultiplier;
                    powers = powers with
                    {
                        PlayerGoldenSpatulaBlock = powers.PlayerGoldenSpatulaBlock * spatula.SustainMultiplier,
                        PlayerGoldenSpatulaHeal = powers.PlayerGoldenSpatulaHeal
                            * ((IHextechHealingMultiplierProvider)spatula).ModifyHealingMultiplicative(owner, owner.Creature, 1m),
                    };
                    break;
                case GlassCannonRune glassCannon:
                    playerDamageMultiplier *= glassCannon.DynamicVars["DamageMultiplier"].BaseValue;
                    powers = powers with { PlayerGlassCannonHealCap = powers.PlayerGlassCannonHealCap ?? glassCannon.HealCapPercent };
                    break;
                case BigStrengthRune:
                    playerDamageMultiplier *= relic.DynamicVars["DamageMultiplier"].BaseValue;
                    break;
                case HeavyHitterRune:
                    heavyHitters++;
                    break;
                case SwiftAndSafeRune:
                    int cards = relic.DynamicVars["CardsNeeded"].IntValue;
                    int artifact = relic.DynamicVars["ArtifactPower"].IntValue;
                    if (cards is < 1 or > short.MaxValue || artifact is < 1 or > short.MaxValue)
                        throw Unsupported("Swift and Safe uses unsupported draw or Artifact values");
                    var captured = new SwiftAndSafeEffect(relic.Id.Entry, (short)cards, (short)artifact);
                    if (swift != null && swift != captured)
                        throw Unsupported("Swift and Safe copies have different draw or Artifact values");
                    swift = captured;
                    break;
                case FanTheHammerRune:
                    int replays = relic.DynamicVars["Replays"].IntValue;
                    decimal damageMultiplier = relic.DynamicVars["DamageMultiplier"].BaseValue;
                    if (replays is < 0 or > short.MaxValue || damageMultiplier is < 0m or > 1m)
                        throw Unsupported("Fan the Hammer uses unsupported replay or damage values");
                    fanTheHammer = new FanTheHammerEffect(relic.Id.Entry, (short)replays, damageMultiplier, -1);
                    break;
            }
        }

        powers = powers with { BoneGuardMultipliers = boneGuardMultipliers.ToArray() };
        if (powers.BurnEntry != null || powers.MyShiniesEntry != null || powers.PlayerGoldrendEntry != null
            || powers.RoyaltiesUpgradeEntry != null)
        {
            powers = powers with
            {
                DragonFruitHp = owner.Relics.OfType<MegaCrit.Sts2.Core.Models.Relics.DragonFruit>()
                    .Where(fruit => !fruit.IsMelted).Select(fruit => fruit.DynamicVars.MaxHp.IntValue).ToArray(),
                HextechGoldMultiplier = owner.Relics.OfType<MegaCrit.Sts2.Core.Models.Relics.BowlerHat>()
                    .Where(hat => !hat.IsMelted)
                    .Aggregate(1m, (multiplier, hat) => multiplier * hat.DynamicVars["GoldIncrease"].BaseValue),
            };
        }

        _capture = new RootCapture(modifier,
            new CombatEffects(effects, judicatorBonus, playerDamageMultiplier, heavyHitters, swift,
                tapDanceEntry, mindCost, -1, statsMultiplier, forgottenSoulEntry, mikaelLimit, -1,
                kingSustainPercent, fanTheHammer, omniDragonSoul, -1, infiniteLoop,
                state.Players[0].GetRelic<DeviantCognitionRune>() != null, powers, explosionArt, blockForge, summonForthEntry,
                starsForges.ToArray(), jeweledGauntlet), state);
    }

    private static bool AllowCapturedModel(AbstractModel? model, string scope)
    {
        if (_capture is not { } capture || model == null)
            return true;

        return scope switch
        {
            "combat_modifier" or "run_modifier" => !ReferenceEquals(model, capture.Modifier),
            "relic" => !IsSupportedRelic(model) && !(model is RelicModel relic && (IsHunterContract(relic) || IsNecrobinderContract(relic) || IsAutomatonContract(relic) || IsSponsorOpeningOrRewardRelic(relic))),
            "enchantment" when model is UniversalSpiral spiral => spiral.DynamicVars["Times"].IntValue != 1,
            "enchantment" when model is EnchantmentModel evolution && IsSponsorEvolution(evolution) => CheckSponsorEvolution(evolution),
            "enchantment" when IsSponsorEntropyEnchantment(model) => CheckSponsorEntropyCompatibility(model),
            "card" when model is BladeWaltzCard => capture.Effects.Powers.BladeWaltzEntry == null,
            "card" when model is TrickMagicCard => !capture.Effects.Powers.TrickMagic,
            "power" => model switch
            {
                HextechBurnPower => capture.Effects.Powers.BurnEntry == null
                    && capture.Effects.Powers.InfernalConduitEntry == null
                    && !capture.Effects.Powers.EnemyFirebrand && (capture.Effects.Enemy & EnemyEffects.Tormentor) == 0,
                HextechTemporaryStrengthLossPower or HextechTemporaryDexterityLossPower => !capture.Effects.Powers.EnemyMasterOfDuality,
                HextechBloodPactTemporaryStrengthPower => (capture.Effects.Enemy & EnemyEffects.BloodPact) == 0,
                HextechHangPower => !capture.Effects.Powers.HangUpgrade,
                HextechAttackReplayPower => !capture.Effects.Powers.TrickMagic,
                HextechSoarPower => !capture.Effects.Powers.EnemyOwl,
                HextechGalvanicPower => !capture.Effects.Powers.EnemyGlobeHead && capture.Effects.Powers.EnemySolidTimeAmount == 0,
                HextechVitalSparkPower => (capture.Effects.Enemy & EnemyEffects.InfestedPrism) == 0,
                HextechPlayerSlowPower or HextechTemporarySlowPower =>
                    (capture.Effects.Enemy & (EnemyEffects.FrostWraith | EnemyEffects.AncientStatue)) == 0,
                _ => true,
            },
            _ => true,
        };
    }

    private static void CompleteCapture(HotRootBundle __result)
    {
        if (_capture is { } capture)
        {
            CapturedRules.Add(__result.Rules.RulesSnapshot, capture.Effects);
            RetainOrbSnapshots(__result);
            if (capture.Effects.MikaelSlot >= 0)
                CaptureMikaelPowerRules(__result.Rules);
        }
    }

    private static void EndCapture(RootCapture? __state) => _capture = __state;

    private static bool AllowTurnSetup(CombatManager manager, Player player, ref Task? task, ref bool __result)
    {
        if (!_ready || manager.DebugOnlyGetState() is not { } state || !HasHextech(state)
            || player.PlayerCombatState is not { Phase: PlayerTurnPhase.Start } playerCombat
            || !SolverController.ShouldAutomaticallySearchNextTurn || SolverController.AutomaticSearchPaused
            || SolverController.SolverDisabled || SolverController.IsMultiplayerSession)
            return true;

        int turn = playerCombat.TurnNumber;
        if (!(turn > 1 && SolverController.TryGetPlannedTurnSetupChoices(state, turn, out _))
            && !PlayerTurnSetupCoordinator.RequiresSolverChoice(player))
            return true;

        // Capture after native setup has finished applying the opening card effects.
        if (turn <= 1 && (player.GetRelic<ReaperFormUpgradeRune>() != null
            || player.GetRelic<DemonFormUpgradeRune>() != null
            || RequiresNativeOpeningForms(player, playerCombat)
            || !string.IsNullOrWhiteSpace(player.GetRelic<SolidTimeRune>()?.SavedRemovedPowerCardsJson)))
        {
            task = null;
            __result = false;
            return false;
        }

        try
        {
            // The coordinator captures synchronously before starting native setup.
            // Check that capture can succeed before allowing it to own the setup task.
            CombatRootSnapshot.CaptureHotRoot(state);
            return true;
        }
        catch (Exception error) when (error is IncompatibleGameplayModException or HotCapacityExceededException)
        {
            Log.Info($"[HextechSolverCompat] Using native turn setup: {error.Message}");
            task = null;
            __result = false;
            return false;
        }
    }

    private static Exception? HandleUnavailableLiveStamp(Exception? __exception, ref ContinuationStamp __result)
    {
        if (!_ready || __exception is not IncompatibleGameplayModException { ModId: "HextechRunes" } error)
            return __exception;

        // A live stamp is also queried outside a search. This value cannot
        // match a route, while root capture still reports the unsupported effect.
        __result = new ContinuationStamp("hextech_unavailable=" + error.Subject);
        return null;
    }

    private static void ModifyHextechDamage(ref CombatHotState s, HotRules rules, byte dealerSlot,
        byte targetSlot, bool isPoweredAttack, int cardIdx, bool capOnlyModifiers, ref decimal __result)
    {
        if (capOnlyModifiers)
            return;

        bool dealerPresent = HotCombatEngine.IsCreatureSlotValid(in s, dealerSlot);
        if (!isPoweredAttack && dealerPresent)
        {
            // The solver's unpowered damage path bypasses the power multipliers.
            ushort surrounded = rules.GetPowerDefId(HotPowerId.SurroundedPower);
            int index = surrounded == 0 ? -1 : HotCombatEngine.FindPowerIndex(in s, targetSlot, surrounded);
            if (index >= 0)
            {
                int facing = s.Powers[index].Aux0;
                HotPowerId backAttack = facing == 1 ? HotPowerId.BackAttackRightPower : HotPowerId.BackAttackLeftPower;
                if (HotCombatEngine.GetPowerAmountById(in s, rules, dealerSlot, backAttack) > 0)
                    __result *= 1.5m;
            }
        }

        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;
        if (isPoweredAttack && targetSlot < 3 && effects.Powers.SlowDefId != 0)
        {
            int index = HotCombatEngine.FindPowerIndex(in s, targetSlot, effects.Powers.SlowDefId);
            if (index >= 0)
                __result *= HextechPlayerSlowPower.ResolveDamageMultiplier(s.Powers[index].Amount);
        }
        if (effects.Powers.HangUpgradeDefId != 0 && targetSlot >= 3)
        {
            int hang = HotCombatEngine.GetPowerAmount(in s, targetSlot, effects.Powers.HangUpgradeDefId);
            if (hang > 0)
                __result *= hang;
        }
        // The first three slots hold the player and their pets. Cards in the
        // simulated piles belong to the local player, including card damage
        // attributed to an enemy or a missing dealer.
        bool playerSource = dealerSlot < 3 ? dealerPresent : cardIdx >= 0;
        if (targetSlot >= 3 && playerSource && HotCombatEngine.IsCreatureSlotValid(in s, targetSlot))
        {
            __result *= effects.PlayerDamageMultiplier;
            if (effects.Powers.PlayerGiantSlayer is { } slayer)
            {
                decimal multiplier = GiantSlayerRune.ResolveDamageMultiplier(s.Enemies[targetSlot - 3].Vital.MaxHp,
                    slayer.HpPerStep, slayer.DamagePerStep, slayer.MaxBonus);
                for (int i = 0; i < slayer.Copies; i++)
                    __result *= multiplier;
            }
            if (effects.Powers.BrandSlots is { } brandSlots)
                foreach (byte slot in brandSlots)
                    __result *= BrandUpgradeRune.CalculateDamageMultiplier(s.RelicStates[slot].Current, effects.Powers.BrandPercent);
            if (dealerSlot < 3 && dealerPresent && (effects.Enemy & EnemyEffects.HandOfBaron) != 0)
                __result *= 0.7m;
            if (dealerSlot == 0 && isPoweredAttack
                && effects.FanTheHammer is { Slot: >= 0 } fan && fan.Slot < s.RelicStateCount
                && (uint)cardIdx < (uint)s.TotalCardCount
                && s.RelicStates[fan.Slot].PreviousOrAux != 0
                && s.Cards[cardIdx].CardUid == s.RelicStates[fan.Slot].PreviousOrAux)
                __result *= fan.DamageMultiplier;
            if (effects.PlayerHeavyHitterCount > 0)
            {
                decimal heavyHitterMultiplier = 1m + Math.Floor(s.Player.MaxHp / 6m) / 100m;
                for (int i = 0; i < effects.PlayerHeavyHitterCount; i++)
                    __result *= heavyHitterMultiplier;
            }
        }

        if (dealerSlot < 3 || !dealerPresent)
            return;

        __result *= effects.StatsMultiplier * effects.Powers.GoldenSpatulaMultiplier * effects.Powers.BaronDamageMultiplier
            * effects.Powers.GoldrendDamageMultiplier * effects.Powers.GoliathSustainMultiplier
            * EnemyAnthonyBiasMultiplier(in s, effects.Powers)
            * EnemyVitalityMultiplier(ref s, dealerSlot, effects) * effects.Powers.GlassCannonDamage
            * effects.Powers.EnemyOverflowMultiplier;
        if (effects.Powers.EnemyDeathWarrant)
            __result *= DeathWarrantEnemyHex.ResolveMultiplier(CountDeathWarrantDebuffs(in s, rules, dealerSlot));
        if ((effects.Enemy & EnemyEffects.AstralBody) != 0)
            __result *= 0.9m;
        if ((effects.Enemy & EnemyEffects.BigStrength) != 0)
            __result *= 1.2m;
        if ((effects.Enemy & EnemyEffects.HeavyHitter) != 0)
            __result *= HeavyHitterEnemyHex.ResolveMultiplier(HotCombatEngine.GetCreatureRef(ref s, dealerSlot).MaxHp);
        if (targetSlot == 0)
        {
            if ((effects.Enemy & EnemyEffects.Judicator) != 0 && s.Player.CurrentHp * 2L < s.Player.MaxHp)
                __result *= 1m + effects.JudicatorBonus;
            if ((effects.Enemy & EnemyEffects.GiantSlayer) != 0)
                __result *= 1m + GiantSlayerEnemyHex.GetBonus(s.Player.MaxHp);
        }
    }

    private static void AppendEffects(HotCombatRulesSnapshot __instance, StringBuilder text)
    {
        if (CapturedRules.TryGetValue(__instance, out CombatEffects? effects))
        {
            if (effects.JeweledGauntlet is { } gauntlet)
            {
                text.Append(";hextech_jeweled_gauntlet=").Append(gauntlet.Chance).Append('/')
                    .Append(gauntlet.Seed).Append('/').Append(gauntlet.Act).Append('/').Append(gauntlet.Floor);
                // Move table indexes are local to this root and shift as the roster changes.
            }

            if ((effects.Enemy & (EnemyEffects.FinalForm | EnemyEffects.Cerberus | EnemyEffects.Inklet)) != 0)
                text.Append(";hextech_enemy_power_tiers=").Append(effects.Powers.FinalFormTier)
                    .Append('/').Append(effects.Powers.CerberusVigor).Append('/').Append(effects.Powers.InkletStacks);

            if (effects.Powers.KingdomArmy is { } army)
                text.Append(";hextech_kingdom_army=").Append(army.PlayerKey).Append('/').AppendJoin("", army.HashPrefix);
            if (effects.Powers.UniversalScope is { } scope)
                text.Append(";hextech_universal_scope=").Append(scope.Chance).Append('/').Append(scope.PlayerKey)
                    .Append('/').AppendJoin("", scope.HashPrefix);
            if (effects.Powers.DawnRegenPercent > 0m)
                text.Append(";hextech_enemy_dawn=").Append(effects.Powers.DawnRegenPercent.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.CourageTier > 0)
                text.Append(";hextech_enemy_courage=").Append(effects.Powers.CourageTier);
            if (effects.Powers.EntomancerHpMultiplier is { } entomancer)
                text.Append(";hextech_entomancer=").Append(entomancer.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.UnityAttackMoves != null)
                text.Append(";hextech_enemy_attack_defense_unity");
            if (effects.Powers.EnemyLightEmUp)
                text.Append(";hextech_enemy_light_em_up");
            if (effects.Powers.HappyAccident is { } accident)
                text.Append(";hextech_happy_accident=").Append(accident.OrbsPerStatus).Append('/').Append(accident.PlayerKey);
            if (effects.Powers.OrbSymbiosis is { } symbiosis)
                text.Append(";hextech_orb_symbiosis=").Append(symbiosis.Copies);
            if (effects.Powers.LifeFlow is { } flow)
                text.Append(";hextech_life_flow=").Append(flow.HealFraction.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.PactsEndUpgrade is { } pactsEnd)
                text.Append(";hextech_pacts_end=").Append(pactsEnd.DamagePerExhaust.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyShrinkRay || effects.Powers.EnemyFirebrand)
                text.Append(";hextech_enemy_hit_powers=").Append(effects.Powers.EnemyShrinkRay).Append('/').Append(effects.Powers.EnemyFirebrand);
            if (effects.Powers.PlayerGiantSlayer is { } slayer)
                text.Append(";hextech_player_giant_slayer=").Append(slayer.Copies).Append('/').Append(slayer.Draw)
                    .Append('/').Append(slayer.HpPerStep).Append('/').Append(slayer.DamagePerStep.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(slayer.MaxBonus.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.ColorDiscovery is { } discovery)
                text.Append(";hextech_color_discovery=").AppendJoin(',', discovery.OptionEntries);
            if (effects.Powers.PlayerBloodthirstEntry != null)
                text.Append(";hextech_bloodthirst=").Append(effects.Powers.PlayerBloodthirstFraction.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyVampirismFraction > 0m)
                text.Append(";hextech_enemy_vampirism=").Append(effects.Powers.EnemyVampirismFraction.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyBloodthirstFraction > 0m)
                text.Append(";hextech_enemy_bloodthirst=").Append(effects.Powers.EnemyBloodthirstFraction.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.DevilsDanceHealPercent > 0m)
                text.Append(";hextech_enemy_devils_dance=").Append(effects.Powers.DevilsDanceHealPercent.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.SpeedDemonBlockPercent > 0m)
                text.Append(";hextech_enemy_speed_demon=").Append(effects.Powers.SpeedDemonBlockPercent.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyFeyMagic)
                text.Append(";hextech_enemy_fey_magic");
            if (effects.Powers.MiseryRuneEntry != null)
                text.Append(";hextech_misery");
            if (effects.Powers.EnemyMasterOfDuality)
                text.Append(";hextech_enemy_master_of_duality");
            if (effects.Powers.MyriadSwordsEntry != null)
                text.Append(";hextech_myriad_swords");
            if (effects.Powers.GlassCannonDamage > 1m)
                text.Append(";hextech_glass_cannon=").Append(effects.Powers.GlassCannonDamage.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.PlayerGlassCannonHealCap is { } glassCannonHealCap)
                text.Append(";hextech_player_glass_cannon_cap=").Append(glassCannonHealCap.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyTwilightVeil)
                text.Append(";hextech_enemy_twilight_veil");
            if (effects.Powers.MoreTheMerrierHeal is { } merrierHeal)
                text.Append(";hextech_more_the_merrier=").Append(merrierHeal.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.HangUpgrade)
                text.Append(";hextech_hang_upgrade");
            if ((effects.Enemy & EnemyEffects.AstralBody) != 0)
                text.Append(";hextech_astral_hp=").Append(effects.Powers.AstralHpMultiplier);
            if (effects.Powers.FossilSuck > 0)
                text.Append(";hextech_fossil_suck=").Append(effects.Powers.FossilSuck);
            if (effects.Powers.SingularityAI is { } singularity)
                text.Append(";hextech_singularity_ai=").Append(singularity.Count).Append('/')
                    .Append(singularity.PlayerKey).AppendJoin("", singularity.HashPrefix);
            if (effects.MikaelSlot >= 0)
                NormalizeEnemyRosterCounters(text, MikaelCounterPrefix, ";hextech_mikael_triggers=");
            if (effects.Powers.PartingShot != null)
                NormalizePartingShotFlight(text);
            if (effects.Powers.MiserableFateDivisor > 0)
                text.Append(";hextech_miserable_fate_divisor=").Append(effects.Powers.MiserableFateDivisor);
            if (effects.Powers.PorcupineThorns > 0)
                text.Append(";hextech_porcupine_thorns=").Append(effects.Powers.PorcupineThorns);
            if (effects.Powers.HastyScribbleHandLimit > 0)
                text.Append(";hextech_hasty_scribble=").Append(effects.Powers.HastyScribbleHandLimit);
            if (effects.Powers.PrecisionEntry != null)
                text.Append(";hextech_precision_focus=").Append(effects.Powers.PrecisionFocus);
            if (effects.Powers.BackToBasics)
                text.Append(";hextech_back_to_basics");
            if (effects.Powers.CeremonialStrength > 0)
                text.Append(";hextech_ceremonial_strength=").Append(effects.Powers.CeremonialStrength);
            if (effects.Powers.ToadThorns > 0)
            {
                text.Append(";hextech_spiny_toad=").Append(effects.Powers.ToadThorns);
                NormalizeEnemyRosterCounters(text, SpinyToadEntryPrefix + "ENEMY_", ";hextech_toad_thorns=");
            }
            if (effects.Powers.StatueSlow > 0)
                text.Append(";hextech_statue_slow=").Append(effects.Powers.StatueSlow);
            if (effects.Powers.InspectLimit > 0)
                text.Append(";hextech_inspect_limit=").Append(effects.Powers.InspectLimit);
            if (effects.Powers.FeastTier > 0)
                text.Append(";hextech_feast_tier=").Append(effects.Powers.FeastTier);
            if (effects.Powers.TestSubjectPainfulStabs > 0)
                text.Append(";hextech_test_subject=").Append(effects.Powers.TestSubjectEnrage)
                    .Append('/').Append(effects.Powers.TestSubjectPainfulStabs);
            if (effects.Powers.PersistentOblivion)
                text.Append(";hextech_persistent_oblivion");
            if ((effects.Enemy & EnemyEffects.HandOfBaron) != 0)
                text.Append(";hextech_baron_damage_multiplier=").Append(effects.Powers.BaronDamageMultiplier);
            if (effects.Powers.CorruptHeartDamage > 0)
                text.Append(";hextech_corrupt_heart_damage=").Append(effects.Powers.CorruptHeartDamage);
            if (effects.Powers.GrandFinale)
                text.Append(";hextech_grand_finale");
            if (effects.Powers.GripThreshold > 0)
                text.Append(";hextech_grip_threshold=").Append(effects.Powers.GripThreshold);
            if (effects.Powers.ShrinkRayEntry != null)
                text.Append(";hextech_shrink_ray=").Append(effects.Powers.ShrinkRayAmount);
            if (effects.Powers.GardenerPercent > 0)
                text.Append(";hextech_gardener_percent=").Append(effects.Powers.GardenerPercent);
            if ((effects.Enemy & EnemyEffects.Myte) != 0)
                text.Append(";hextech_myte_cards=").Append(effects.Powers.MyteCards);
            if (effects.Powers.WarmogsThreshold > 0)
                text.Append(";hextech_enemy_warmogs_spirit=").Append(effects.Powers.WarmogsThreshold);
            if (effects.Powers.PlayerTanksShieldEntry != null)
                text.Append(";hextech_player_tanks_shield=").Append(effects.Powers.PlayerTanksShieldBlock);
            if (effects.Powers.TanksShieldBlock > 0)
                text.Append(";hextech_tanks_shield=").Append(effects.Powers.TanksShieldBlock);
            if (effects.Powers.MountainSoul)
                text.Append(";hextech_mountain_soul");
            if (effects.Powers.JackpotUpgrade)
                text.Append(";hextech_jackpot=1");
            if (effects.Powers.CorrosiveWaveUpgrade)
                text.Append(";hextech_corrosive_wave");
            if (effects.Powers.ScrollOfBiting)
                text.Append(";hextech_scroll_of_biting");
            if (effects.Powers.AeonglassWithers is int withers)
                text.Append(";hextech_aeonglass_withers=").Append(withers);
            if (effects.Powers.MountainBlockPercent > 0m)
                text.Append(";hextech_mountain_block=").Append(effects.Powers.MountainBlockPercent.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.PlayerReforgedHelmetCount > 0)
                text.Append(";hextech_player_reforged_helmet=").Append(effects.Powers.PlayerReforgedHelmetCount);
            if (effects.Powers.EnemyDualWield)
                text.Append(";hextech_enemy_dual_wield");
            if (effects.Powers.PlayerEightPennyEntry is not null)
                text.Append(";hextech_player_eight_penny=").Append(effects.Powers.PlayerEightPennyReplays);
            if (effects.Powers.EnemySerpentsFang > 0)
                text.Append(";hextech_enemy_serpents_fang=").Append(effects.Powers.EnemySerpentsFang);
            if (effects.Powers.DefendUpgrade)
                text.Append(";hextech_defend_upgrade");
            if (effects.Powers.EnemyBasicsLimit > 0)
                text.Append(";hextech_enemy_basics_limit=").Append(effects.Powers.EnemyBasicsLimit);
            if (effects.Powers.Feed is { } feed)
                {
                text.Append(";hextech_feed_other_scale=").Append(feed.OtherScale.ToString(CultureInfo.InvariantCulture));
                foreach (var dragon in feed.Dragons)
                    text.Append(";hextech_nine_dragon=").Append(dragon.Bonus.ToString(CultureInfo.InvariantCulture))
                        .Append('/').Append(dragon.Active);
            }
            if (effects.Powers.EnemyVitalitySurge)
                text.Append(";hextech_enemy_vitality_surge");
            if (effects.Powers.MyShiniesEntry != null)
                text.Append(";hextech_my_shinies");
            if (effects.Powers.EnemySwiftThreshold > 0)
                text.Append(";hextech_enemy_swift_threshold=").Append(effects.Powers.EnemySwiftThreshold);
            if (effects.Powers.EnemyLoopDrawReduction > 0)
                text.Append(";hextech_enemy_loop=").Append(effects.Powers.EnemyLoopDrawReduction);
            if (effects.Powers.EnemyAncientWineHeal > 0m)
                text.Append(";hextech_enemy_ancient_wine=").Append(effects.Powers.EnemyAncientWineHeal.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.PlayerJeweledGauntlet is { } playerGauntlet)
                text.Append(";hextech_player_jeweled_gauntlet=").AppendJoin("", playerGauntlet.HashPrefix);
            if (effects.Powers.StormUpgrade)
                text.Append(";hextech_storm_upgrade");
            if (effects.Powers.UnsealedThrone is { } throne)
                text.Append(";hextech_unsealed_throne=").Append(throne.Energy).Append('/').Append(throne.Copies);
            if (effects.Powers.SerpentFormOpeningPlay)
                text.Append(";hextech_serpent_form_opening");
            if (effects.Powers.MythicFormOpeningPlay)
                text.Append(";hextech_mythic_form_opening");
            if (effects.Powers.VoidFormOpeningPlay)
                text.Append(";hextech_void_form_opening");
            if (effects.Powers.EnemyBlueCandleMedkit)
                text.Append(";hextech_enemy_blue_candle_medkit");
            if (effects.Powers.EnemySkulkingColony)
                text.Append(";hextech_enemy_skulking_colony");
            if (effects.Powers.EnemyAnthonyBias)
                text.Append(";hextech_enemy_anthony_bias");
            if (effects.Powers.ArcanePunch is { } punch)
                text.Append(";hextech_arcane_punch=").Append(punch.Attacks).Append('/').Append(punch.Energy);
            if (effects.Powers.Rekindle is { } rekindle)
                text.Append(";hextech_rekindle=").Append(rekindle.Cards).Append('/').Append(rekindle.Energy);
            if (effects.Powers.UnbrokenSong is { } song)
                text.Append(";hextech_unbroken_song=").Append(song.Stretch);
            if (effects.Powers.PlayerFirstAidBlock != 1m || effects.Powers.PlayerFirstAidHeal != 1m)
                text.Append(";hextech_player_first_aid=")
                    .Append(effects.Powers.PlayerFirstAidBlock.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.Powers.PlayerFirstAidHeal.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyDeathWarrant)
                text.Append(";hextech_enemy_death_warrant=1");
            if (effects.Powers.EnemyBadTaste)
                text.Append(";hextech_enemy_bad_taste=1");
            if (effects.Powers.EnemyChargeUp)
                text.Append(";hextech_enemy_charge_up=1");
            if (effects.Powers.EnemySpinToWin)
                text.Append(";hextech_enemy_spin_to_win");
            if (effects.Powers.RallyingCallEntry != null)
                text.Append(";hextech_rallying_call");
            if (effects.Powers.VenerateUpgradeEntry != null)
                text.Append(";hextech_venerate_upgrade");
            if (effects.Powers.EnemyRecycleBin)
                text.Append(";hextech_enemy_recycle_bin");
            if (effects.Powers.HittingStrideEntry != null)
                text.Append(";hextech_hitting_stride");
            if (effects.Powers.DeadeyeAimBonus != 0m)
                text.Append(";hextech_deadeye=").Append(effects.Powers.DeadeyeAimBonus.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemyDuffsVintageThreshold > 0)
                text.Append(";hextech_enemy_duffs_vintage=").Append(effects.Powers.EnemyDuffsVintageThreshold);
            if (effects.Powers.DuffsVintageEntry != null)
                text.Append(";hextech_duffs_vintage=").Append(effects.Powers.DuffsVintageReduction);
            if (effects.Powers.BodyguardUpgradeEntry != null)
                text.Append(";hextech_bodyguard_upgrade");
            if (effects.Powers.BigKnife)
                text.Append(";hextech_big_knife");
            if (effects.Powers.EnemyClownCollege)
                text.Append(";hextech_enemy_clown_college");
            if (effects.Powers.EnemyApotheosis)
                text.Append(";hextech_enemy_apotheosis");
            if (effects.Powers.EnemySolidTimeAmount > 0)
                text.Append(";hextech_enemy_solid_time=").Append(effects.Powers.EnemySolidTimeAmount);
            if (effects.Powers.GrowingStronger is { } stronger)
                text.Append(";hextech_growing_stronger=").Append(stronger.PlayerKey).Append('/').AppendJoin("", stronger.HashPrefix);
            if (effects.Powers.MechaKnightMoves != null)
                text.Append(";hextech_enemy_mecha_knight");
            if (effects.Powers.ChomperDazed > 0)
                text.Append(";hextech_chomper=").Append(effects.Powers.ChomperDazed);
            if (effects.Powers.WhirlwindUpgrade)
                text.Append(";hextech_whirlwind_upgrade");
            if (effects.Powers.SoulFyshBeckons > 0)
                text.Append(";hextech_soul_fysh=").Append(effects.Powers.SoulFyshBeckons);
            if (effects.Powers.TauntEntry != null)
                text.Append(";hextech_taunt=").Append(effects.Powers.TauntDraw);
            if (effects.Powers.BrandEntry != null)
                text.Append(";hextech_brand_upgrade=").Append(effects.Powers.BrandPercent.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.SoulUpgradeEntry != null)
                text.Append(";hextech_soul_upgrade=").Append(effects.Powers.SoulUpgradeEnergy);
            if (effects.Powers.EurekaEntry != null)
                text.Append(";hextech_eureka=").Append(effects.Powers.EurekaEnergy);
            if (effects.Powers.PreparedForgeEntry != null)
                text.Append(";hextech_prepared_forge=").Append(effects.Powers.PreparedForgeDraw);
            if (effects.Powers.SummonForge is { } summon)
                text.Append(";hextech_summon_forge=").Append(summon.Amount);
            if (effects.Powers.VigorForgeEntry != null)
                text.Append(";hextech_vigor_forge=").Append(effects.Powers.VigorForgeAmount);
            if (effects.Powers.ViolentChordEntry != null)
                text.Append(";hextech_violent_chord");
            if (effects.Powers.LeafSlimeInterval > 0)
                text.Append(";hextech_leaf_slime_interval=").Append(effects.Powers.LeafSlimeInterval);
            if (effects.Powers.VineShamblerInterval > 0)
                text.Append(";hextech_vine_shambler_interval=").Append(effects.Powers.VineShamblerInterval);
            if (effects.Powers.MixedFeelingsEntry != null)
                text.Append(";hextech_mixed_feelings=").Append(effects.Powers.MixedFeelingsJoyCount);
            if (effects.Powers.TarotCloth is { } tarot)
                text.Append(";hextech_tarot_cloth_replays=").Append(tarot.Replays);
            if (effects.Powers.Nightmare)
                text.Append(";hextech_nightmare");
            if (effects.Powers.GoliathHpMultiplier != 1m)
                text.Append(";hextech_goliath=").Append(effects.Powers.GoliathHpMultiplier.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(effects.Powers.GoliathSustainMultiplier.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.GoldrendDamageMultiplier != 1m)
                text.Append(";hextech_goldrend_damage=").Append(effects.Powers.GoldrendDamageMultiplier.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.TungstenRodReduction > 0)
                text.Append(";hextech_tungsten_rod=").Append(effects.Powers.TungstenRodReduction);
            if (effects.Powers.RepulsorSlippery > 0)
                text.Append(";hextech_repulsor_slippery=").Append(effects.Powers.RepulsorSlippery);
            if (effects.Powers.EnemyDamageSlot >= 0)
                NormalizeEnemyRosterCounters(text, EnemyDamageEntryPrefix, ";hextech_enemy_damage=");
            if (effects.Powers.ProteinShakeSlot >= 0)
                NormalizeEnemyRosterCounters(text, ProteinShakeEntryPrefix, ";hextech_protein_shake_block=");
            if (effects.Powers.HungerLimit > 0)
                text.Append(";hextech_hunger_limit=").Append(effects.Powers.HungerLimit);
            if (effects.Powers.MatriarchInterval > 0)
                text.Append(";hextech_matriarch_interval=").Append(effects.Powers.MatriarchInterval);
            if (effects.Powers.SwordEvokeFocus is int sword)
                text.Append(";hextech_draw_your_sword=").Append(sword).Append('/').Append(effects.Powers.SwordConvertsFocus);
            if (effects.Powers.CoreOverloadEntry != null)
                text.Append(";hextech_core_overload_focus=").Append(effects.Powers.CoreOverloadFocus);
            if (effects.Powers.EnemyFan is { } enemyFan)
            {
                NormalizeEnemyFanContinuation(text);
                text.Append(";hextech_enemy_fan_chance=").Append(enemyFan.Chance);
            }
            if (effects.Powers.TankEngineSlot >= 0)
                NormalizeTankEngineContinuation(text);
            if (effects.Powers.Hopper is not null)
                NormalizeHopperContinuation(text);
            if (effects.Powers.CantTouchThis is { } buffer)
                text.Append(";hextech_cant_touch_this=").Append(buffer.MinCost.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(buffer.Buffer);
            if (effects.Powers.BoneGuardMultipliers is { Length: > 0 } boneGuard)
            {
                text.Append(";hextech_bone_guard=");
                foreach (decimal multiplier in boneGuard)
                    text.Append(multiplier.ToString(CultureInfo.InvariantCulture)).Append('/');
            }

            if (effects.Powers.GoldenSpatulaMultiplier != 1m)
                text.Append(";hextech_golden_spatula=").Append(
                    effects.Powers.GoldenSpatulaMultiplier.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.OminousPactEntry != null)
                text.Append(";hextech_ominous_pact");
            if (effects.Powers.FuriousGlareEntry != null)
                text.Append(";hextech_furious_glare=").Append(
                    effects.Powers.FuriousGlareStrength.ToString(CultureInfo.InvariantCulture));
            if (effects.Powers.EnemySoulEater != null)
                text.Append(";hextech_enemy_soul_eater");
            text.Append(";hextech_enemy_effects=").Append((ulong)effects.Enemy).Append('/')
                .Append(effects.JudicatorBonus.ToString(CultureInfo.InvariantCulture));
            text.Append(";hextech_player_damage=")
                .Append(effects.PlayerDamageMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                .Append(effects.PlayerHeavyHitterCount);
            if (effects.Powers.PlayerGoldenSpatulaBlock != 1m || effects.Powers.PlayerGoldenSpatulaHeal != 1m)
                text.Append(";hextech_player_spatula=")
                    .Append(effects.Powers.PlayerGoldenSpatulaBlock.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.Powers.PlayerGoldenSpatulaHeal.ToString(CultureInfo.InvariantCulture));
            if (effects.InfiniteLoop is { } loop)
                text.Append(";hextech_infinite_loop=").Append(loop.Energy);
            if (effects.ExplosionArt is { } explosion)
                text.Append(";hextech_explosion_art=").Append(explosion.Cards);
            if (effects.BlockForge is { } forge)
                text.Append(";hextech_block_forge=").Append(forge.Block);
            if (effects.SummonForthEntry != null)
                text.Append(";hextech_summon_forth=1");
            foreach (StarsForgeEffect stars in effects.StarsForges)
                text.Append(";hextech_stars_forge=").Append(stars.Entry).Append('/').Append(stars.Stars);
            if (effects.DeviantCognition)
                text.Append(";hextech_deviant_cognition=1");
            if (effects.Powers.PlayerDualWieldEntry is { } dualWield)
                text.Append(";hextech_player_dual_wield=").Append(dualWield);
            if (effects.Powers.InfernalConduitEntry is { } conduit)
                text.Append(";hextech_infernal_conduit=").Append(conduit);
            if (effects.Powers.BurnEntry != null || effects.Powers.VeilStacks != 0)
            {
                text.Append(";hextech_power_effects=").Append(effects.Powers.BurnStacks).Append('/')
                    .Append(effects.Powers.GoldPerDamage).Append('/').Append(effects.Powers.VeilStacks).Append('/')
                    .Append(effects.Powers.HextechGoldMultiplier.ToString(CultureInfo.InvariantCulture));
                if (effects.Powers.DragonFruitHp is { Length: > 0 } hp)
                    text.Append('/').AppendJoin(',', hp);
            }
            if (effects.MindCost != 0 || effects.StatsMultiplier != 1m || effects.TapDanceEntry != null)
                text.Append(";hextech_extra=").Append(effects.MindCost).Append('/')
                    .Append(effects.StatsMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.TapDanceEntry);
            if (effects.ForgottenSoulEntry != null || effects.MikaelLimit != 0 || effects.KingSustainPercent != 0m
                || effects.FanTheHammer != null || effects.OmniDragonSoul != null || effects.CompensationSlot >= 0)
                text.Append(";hextech_soul_enemy=").Append(effects.ForgottenSoulEntry).Append('/')
                    .Append(effects.MikaelLimit).Append('/')
                    .Append(effects.KingSustainPercent.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.FanTheHammer?.Entry).Append('/')
                    .Append(effects.FanTheHammer?.Replays).Append('/')
                    .Append(effects.FanTheHammer?.DamageMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.OmniDragonSoul?.Tier).Append('/')
                    .Append(effects.OmniDragonSoul?.Seed).Append('/')
                    .Append(effects.OmniDragonSoul?.Act).Append('/')
                    .Append(effects.OmniDragonSoul?.Floor).Append('/')
                    .Append(effects.CompensationSlot);
        }
    }

    private static void ClassifySwiftAndSafe(RelicModel relic, ref bool isStateful)
    {
        if (relic is UniversalScopeRuneBase && _capture?.Effects.Powers.UniversalScope?.Entry == relic.Id.Entry)
            isStateful = true;
        if (_capture != null && IsHunterContract(relic))
            isStateful = true;
        if (_capture != null && relic is SwiftAndSafeRune or FanTheHammerRune or CorruptedBranchRune or CircleOfDeathRune or UnbrokenSongRune or InfernalConduitRune or KingdomArmyRune or SendThemInRune or HappyAccidentRune or ColorDiscoveryRune or ScaredStiffRune or BrandUpgradeRune or ArcanePunchRune or RekindleRune or JeweledGauntletRune or TriPrismRune or ThreeSacredTreasuresQuestRune or WoogletsWitchcapQuestRune or IcathiasFallQuestRune or SpeedDemonRune or OvertoneRune or EarthAwakensRune or DevilsDanceRune)
            isStateful = true;
    }

    private static void DefineSwiftAndSafe(List<HotRelicDef> relics)
    {
        if (_capture is not { } capture)
            return;

        if (capture.Effects.SwiftAndSafe is { } swift)
        {
            int index = relics.FindIndex(definition => definition.Entry == swift.Entry);
            if (index < 0)
                throw Unsupported("Swift and Safe definition could not be captured");
            HotRelicDef definition = relics[index];
            relics[index] = new HotRelicDef
            {
                DefId = definition.DefId, Entry = definition.Entry, HookMask = HotHookMask.AfterCardDrawn,
                IsStateful = true, IsTracked = false, CanHealPlayer = false, CanGenerateUnknown = false,
                PrimaryValue = swift.CardsNeeded, SecondaryValue = swift.Artifact,
            };
        }
        if (capture.Effects.FanTheHammer is { } fan)
        {
            int index = relics.FindIndex(definition => definition.Entry == fan.Entry);
            if (index < 0)
                throw Unsupported("Fan the Hammer definition could not be captured");
            HotRelicDef definition = relics[index];
            relics[index] = new HotRelicDef
            {
                DefId = definition.DefId, Entry = definition.Entry,
                HookMask = HotHookMask.ModifyCardPlayCount | HotHookMask.AfterCardPlayed,
                IsStateful = true, IsTracked = false, CanHealPlayer = false, CanGenerateUnknown = false,
                PrimaryValue = fan.Replays, SecondaryValue = (short)Math.Round(fan.DamageMultiplier * 1000m),
            };
        }
    }

    private static void CaptureSwiftAndSafe(RelicModel relic, ref HotRelicState __result)
    {
        if (_capture?.Effects.Powers.UniversalScope?.Leader == relic)
            __result = new HotRelicState { Current = (int)ScopeOrdinalField.GetValue(relic)! };
        if (_capture != null && relic is SpeedDemonRune speedDemon)
            __result = new HotRelicState { Current = PlayerSpeedDemonTriggered(speedDemon) ? 1 : 0 };
        if (_capture != null && IsHunterContract(relic))
            __result = CaptureHunterContractState(relic);
        if (_capture != null && relic is DevilsDanceRune dance)
            __result = new HotRelicState { Current = dance.SavedAttacksPlayedThisCombat };
        if (_capture != null && relic is EarthAwakensRune earth)
            __result = new HotRelicState { Current = earth.SavedCardsDrawnThisCombat };
        if (_capture != null && relic is OvertoneRune overtone)
            __result = CaptureOvertoneState(overtone);
        if (_capture != null && relic is IcathiasFallQuestRune icathia)
            __result = new HotRelicState { Current = icathia.SavedQuestProgress, PreviousOrAux = icathia.SavedQuestCompleted ? 1 : 0 };
        if (_capture != null && relic is WoogletsWitchcapQuestRune witchcap)
            __result = CaptureWitchcapState(witchcap);
        if (_capture != null && relic is ThreeSacredTreasuresQuestRune quest)
            __result = CaptureSacredTreasuresState(quest);
        if (_capture != null && relic is TriPrismRune prism)
            __result = CaptureTriPrismState(prism);
        if (_capture != null && relic is JeweledGauntletRune gauntlet)
            __result = new HotRelicState { Current = (int)JeweledGauntletOrdinal.GetValue(gauntlet)! };
        if (_capture != null && relic is ArcanePunchRune punch)
            __result = new HotRelicState { Current = punch.SavedAttacksPlayedThisCombat };
        if (_capture != null && relic is RekindleRune rekindle)
            __result = new HotRelicState { Current = rekindle.SavedExhaustedCardsThisCombat };
        if (_capture != null && relic is BrandUpgradeRune brand)
            __result = new HotRelicState { Current = brand.SavedCounter };
        if (_capture != null && relic is SendThemInRune send)
            __result = new HotRelicState { Current = SendThemInOrdinal(send) };
        if (_capture != null && relic is KingdomArmyRune army)
            __result = new HotRelicState { Current = (int)KingdomArmyOrdinal.GetValue(army)! };
        if (_capture != null && relic is ColorDiscoveryRune discovery)
            __result = new HotRelicState { Current = discovery.SavedOfferedThisCombat ? 1 : 0 };
        if (_capture != null && relic is ScaredStiffRune scared)
            __result = new HotRelicState { Current = (int)ScaredStiffOrdinal.GetValue(scared)! };
        if (_capture != null && relic is HappyAccidentRune accident)
            __result = new HotRelicState { Current = (int)HappyAccidentOrdinal.GetValue(accident)! };
        if (_capture != null && relic is InfernalConduitRune conduit)
            __result = new HotRelicState { Current = conduit.SavedPendingEnergy };
        if (_capture?.Effects.Powers.UnbrokenSong is not null && relic is UnbrokenSongRune song)
            __result = CaptureUnbrokenSong(song);
        if (_capture != null && relic is CorruptedBranchRune branch)
            __result = new HotRelicState { Current = branch.SavedGeneratedCardsThisCombat };
        if (_capture != null && relic is CircleOfDeathRune circle)
            __result = new HotRelicState { Current = (int)AccessTools.DeclaredField(
                typeof(CircleOfDeathRune), "_localTargetRollOrdinal").GetValue(circle)! };
        if (_capture != null && relic is SwiftAndSafeRune swift)
            __result = new HotRelicState { Current = swift.SavedCardsDrawnThisCombat };
        if (_capture != null && relic is FanTheHammerRune fan)
        {
            bool triggered = (bool)AccessTools.DeclaredField(typeof(FanTheHammerRune), "_triggeredThisTurn")!.GetValue(fan)!;
            __result = new HotRelicState { Current = triggered ? 1 : 0 };
        }
    }

    private static void DispatchSwiftAndSafe(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx)
    {
        if (hook != HotHookMask.AfterCardDrawn
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.SwiftAndSafe is not { } swift
            || activeRelicIdx >= rules.ActiveRelics.Length || s.Player.CurrentHp <= 0)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        HotRelicDef definition = rules.Relics[relic.RelicDefId];
        if (definition.Entry != swift.Entry || relic.StateSlot >= s.RelicStateCount)
            return;

        int count = ++s.RelicStates[relic.StateSlot].Current;
        if (count % definition.PrimaryValue == 0)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.ArtifactPower, definition.SecondaryValue);
    }
}
