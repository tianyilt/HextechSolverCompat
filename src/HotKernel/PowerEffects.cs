using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record PowerEffects(bool EnemyApotheosis = false, bool BigKnife = false, bool EnemyClownCollege = false, int EnemySolidTimeAmount = 0, string? PlayerSolidTimeEntry = null, GrowingStrongerEffect? GrowingStronger = null, bool WhirlwindUpgrade = false, bool BulletTimeUpgrade = false, int ChomperDazed = 0,
        HashSet<(ushort Monster, short Node)>? ChomperMoves = null,
        HashSet<(ushort Monster, short Node)>? PunchConstructMoves = null, HashSet<(ushort Monster, short Node)>? MechaKnightMoves = null, string? HittingStrideEntry = null, bool EnemyRecycleBin = false, decimal DeadeyeAimBonus = 0m, decimal DawnRegenPercent = 0m, int CourageTier = 0, decimal? EntomancerHpMultiplier = null, HashSet<(ushort Monster, short Node)>? UnityAttackMoves = null,
        KingdomArmyEffect? KingdomArmy = null, KingdomArmyEffect? SendThemIn = null, UniversalScopeEffect? UniversalScope = null, bool EnemyFeyMagic = false, int FeyMagicSlot = -1, string? PlayerDualWieldEntry = null, string? InfernalConduitEntry = null, string? BurnEntry = null, int BurnStacks = 0, int GoldPerDamage = 0,
        ushort BurnDefId = 0, ushort SlowDefId = 0, ushort TemporarySlowDefId = 0, int FrostSlot = -1,
        int VeilStacks = 0, int[]? DragonFruitHp = null, decimal HextechGoldMultiplier = 1m,
        int FinalFormTier = 0, int FinalFormSlot = -1, ushort PlatingDefId = 0,
        int CerberusVigor = 0, ushort VigorDefId = 0, int InkletStacks = 0,
        decimal[]? BoneGuardMultipliers = null, CantTouchThisEffect? CantTouchThis = null,
        int GripThreshold = 0, int GripSlot = -1, CorruptedBranchEffect? CorruptedBranch = null,
        EnemyFanEffect? EnemyFan = null, string? UltimateRefreshEntry = null,
        int HungerLimit = 0, int HungerCount = 0, int HungerSlot = -1,
        string? CoreOverloadEntry = null, int CoreOverloadFocus = 0,
        int MatriarchInterval = 0, bool MatriarchConsumed = false, int MatriarchSlot = -1,
        ArchmageEffect? Archmage = null, bool DivineConsumed = false, int DivineSlot = -1,
        HotOrbId[]? VoltaicHistory = null, int VoltaicSlot = -1,
        int EnemyDamageSlot = -1, ushort BloodPactDefId = 0,
        bool EnemyOminousPact = false, EnemySoulEaterEffect? EnemySoulEater = null, ushort EnemyDoomDefId = 0, string? NecrobinderContractEntry = null, string? HunterContractEntry = null,
        string? AutomatonContractEntry = null, bool AutomatonConvertsOrbs = false,
        string? BorrowedTimeUpgradeEntry = null, int BorrowedTimeSlot = -1, int EnemyDoomsday = 0, bool CrashLandingUpgrade = false, bool PersistentRage = false, bool PersistentReflect = false, bool EnemyCorrosion = false, bool EnemyShrinkRay = false, bool EnemyFirebrand = false, ushort EnemyShrinkDefId = 0,
        ColorDiscoveryEffect? ColorDiscovery = null, GiantSlayerEffect? PlayerGiantSlayer = null,
        string? PlayerGoldrendEntry = null, int GoldrendPerHit = 0, string? BashUpgradeEntry = null, string? GroundedEntry = null, string? HeldShotEntry = null, int HeldShotBlock = 0,
        PactsEndUpgradeEffect? PactsEndUpgrade = null, ScaredStiffEffect? ScaredStiff = null, LifeFlowEffect? LifeFlow = null,
        string? PlayerBloodthirstEntry = null, decimal PlayerBloodthirstFraction = 0m, decimal EnemyBloodthirstFraction = 0m, decimal EnemyVampirismFraction = 0m,
        TarotClothEffect? TarotCloth = null, ushort EnemyBufferDefId = 0,
        string? BladeWaltzEntry = null, string? ClawUpgradeEntry = null, MadScientistEffect? MadScientist = null,
        OrbSymbiosisEffect? OrbSymbiosis = null, HappyAccidentEffect? HappyAccident = null, bool EchoFormOpeningPlay = false,
        bool SerpentFormOpeningPlay = false, bool MythicFormOpeningPlay = false, bool VoidFormOpeningPlay = false, bool StormUpgrade = false,
        PlayerJeweledGauntletEffect? PlayerJeweledGauntlet = null, TriPrismEffect? TriPrism = null, string? MyriadSwordsEntry = null, string? VampireCrawlerEntry = null,
        bool TrickMagic = false, string? TrickMagicEntry = null, ushort AttackReplayDefId = 0, ushort TrickBufferDefId = 0,
        string? ImmortalBoneEntry = null, decimal ImmortalBoneHealFraction = 0m,
        string? MasterOfDualityEntry = null, bool EnemyMasterOfDuality = false,
        ushort DualityStrengthLoss = 0, ushort DualityDexterityLoss = 0, bool QueenConsumed = false, int QueenSlot = -1,
        string? OminousPactEntry = null, string? FuriousGlareEntry = null, decimal FuriousGlareStrength = 0m, decimal GoldenSpatulaMultiplier = 1m,
        Dictionary<uint, int>? ProteinShakeDelayed = null, int ProteinShakeSlot = -1,
        string? VigorForgeEntry = null, int VigorForgeAmount = 0,
        string? CorpseExplosionEntry = null, string? ShrinkRayEntry = null, int ShrinkRayAmount = 0,
        int GardenerPercent = 0, int MyteCards = 0, bool GrandFinale = false, ushort PrismPowerDefId = 0,
        int CorruptHeartDamage = 0, bool PersistentOblivion = false, decimal BaronDamageMultiplier = 1m,
        string? PlayerManipulateRealityEntry = null, MiseryEffect? Misery = null, string? MiseryRuneEntry = null, string? RoyaltiesUpgradeEntry = null, decimal AstralHpMultiplier = 1m, decimal EnemyOverflowMultiplier = 1m, decimal GlassCannonDamage = 1m, decimal? PlayerGlassCannonHealCap = null, bool HangUpgrade = false, ushort HangUpgradeDefId = 0, int FossilSuck = 0,
        int TestSubjectEnrage = 0, int TestSubjectPainfulStabs = 0, int FeastTier = 0, int FeastSlot = -1,
        int? SwordEvokeFocus = null, bool SwordConvertsFocus = false,
        int InspectLimit = 0, int InspectPrevented = 0, int InspectSlot = -1,
        int ToadThorns = 0, int ToadRoundSlot = -1, int ToadEnemySlot = -1, int StatueSlow = 0,
        bool BackToBasics = false, int CeremonialStrength = 0,
        SummonForgeEffect? SummonForge = null, SummonForgeEffect? NecrobinderForge = null, string? PrecisionEntry = null, int PrecisionFocus = 0, EnemyCorruptedBranchEffect? EnemyBranch = null,
        int HastyScribbleHandLimit = 0, CircleOfDeathEffect? CircleOfDeath = null, int PorcupineThorns = 0,
        int MiserableFateDivisor = 0, PartingShotEffect? PartingShot = null,
        SingularityAIEffect? SingularityAI = null, int RepulsorSlippery = 0, int TungstenRodReduction = 0,
        string? HeavenlyDrillEntry = null, bool EnemyLightEmUp = false, int EnemyAttackCostSlot = -1, int EnemyAttackCostPeriod = 0,
        string? PlayerSpeedDemonEntry = null, decimal SpeedDemonBlockPercent = 0m, decimal DevilsDanceHealPercent = 0m, DevilsDanceEffect? PlayerDevilsDance = null, decimal GoldrendDamageMultiplier = 1m,
        decimal GoliathHpMultiplier = 1m, decimal GoliathSustainMultiplier = 1m, bool Nightmare = false,
        string? MixedFeelingsEntry = null, int MixedFeelingsJoyCount = 0,
        string? ViolentChordEntry = null, int LeafSlimeInterval = 0, bool LeafSlimeConsumed = false, int LeafSlimeSlot = -1,
        int SlimedBerserkerCards = 0, bool SlimedBerserkerConsumed = false, int SlimedBerserkerSlot = -1,
        int VineShamblerInterval = 0, bool VineShamblerConsumed = false, int VineShamblerSlot = -1,
        string? PreparedForgeEntry = null, int PreparedForgeDraw = 0,
        string? BodyguardUpgradeEntry = null, int SoulFyshBeckons = 0,
        string? TauntEntry = null, int TauntDraw = 0,
        string? BrandEntry = null, decimal BrandPercent = 0m, byte[]? BrandSlots = null,
        string? SoulUpgradeEntry = null, int SoulUpgradeEnergy = 0,
        decimal MountainBlockPercent = 0m, string? EurekaEntry = null, int EurekaEnergy = 0,
        bool ScrollOfBiting = false, int? AeonglassWithers = null,
        int EnemyDuffsVintageThreshold = 0, string? DuffsVintageEntry = null, int DuffsVintageReduction = 0, int PlayerReforgedHelmetCount = 0,
        MindOverMatterEffect? PlayerMindOverMatter = null, PlayerSingularityAIEffect? PlayerSingularityAI = null, BlankCheckEffect? BlankCheck = null,
        int TanksShieldBlock = 0, string? PlayerTanksShieldEntry = null, int PlayerTanksShieldBlock = 0,
        int WarmogsThreshold = 0, int WarmogsDraws = 0, int WarmogsSlot = -1, bool MountainSoul = false, bool CorrosiveWaveUpgrade = false, string? VenerateUpgradeEntry = null, string? RallyingCallEntry = null,
        int NightstalkingDraws = -1, int NightstalkingSlot = -1, GalacticGiftEffect? GalacticGift = null, bool EnemySpinToWin = false, bool EnemyChargeUp = false, bool EnemyBadTaste = false, bool EnemyDeathWarrant = false, HopperEffect? Hopper = null, bool JackpotUpgrade = false,
        bool Prelude = false, KingForgers? KingForgers = null, decimal ProtectionForgeSustain = 1m, decimal PlayerFirstAidBlock = 1m, decimal PlayerFirstAidHeal = 1m,
        decimal PlayerGoldenSpatulaBlock = 1m, decimal PlayerGoldenSpatulaHeal = 1m,
        bool EnemyTwilightVeil = false, decimal MoreTheMerrierBlock = 1m, decimal? MoreTheMerrierHeal = null,
        int EnemySwiftThreshold = 0, int EnemySwiftDraws = 0, int EnemySwiftSlot = -1, UnbrokenSongEffect? UnbrokenSong = null,
        bool EnemyVitalitySurge = false, string? MyShiniesEntry = null,
        int EnemyBasicsLimit = 0, int EnemyBasicsPlays = 0, int EnemyBasicsSlot = -1, FeedEffect? Feed = null,
        int EnemySerpentsFang = 0, GiantSerpentsFangEffect? GiantSerpentsFang = null, string? DoubleExistenceEntry = null, ThoughtOverwriteEffect? ThoughtOverwrite = null, SomethingFromNothingEffect? SomethingFromNothing = null, SacredTreasuresEffect? SacredTreasures = null, WitchcapEffect? Witchcap = null, IcathiasFallEffect? IcathiasFall = null, OvertoneEffect? Overtone = null, EarthAwakensEffect? EarthAwakens = null, string? PlayerEndlessRotationEntry = null, bool DefendUpgrade = false, bool StrikeUpgrade = false, StrikeGrowthEffect? StrikeGrowth = null,
        bool TankEngine = false, int TankEngineSlot = -1,
        bool EnemyOwl = false, bool EnemyGlobeHead = false, ushort HextechSoarDefId = 0, ushort HextechGalvanicDefId = 0,
        bool MindToMatter = false, bool EnemyAnthonyBias = false, int PermanentDeckCount = -1, int PermanentDeckSlot = -1,
        RekindleEffect? Rekindle = null, ArcanePunchEffect? ArcanePunch = null, UnsealedThroneEffect? UnsealedThrone = null,
        int LivingFogSkills = -1, int LivingFogSlot = -1,
        int EnemyLoopDrawReduction = 0, decimal EnemyAncientWineHeal = 0m, bool EnemyBlueCandleMedkit = false, string? PlayerBlueCandleEntry = null, bool EnemySkulkingColony = false,
        bool EnemyDualWield = false, string? PlayerEightPennyEntry = null, int PlayerEightPennyReplays = 0);

    private sealed record CantTouchThisEffect(string Entry, decimal MinCost, int Buffer, ushort BufferDefId = 0);
    private sealed record TarotClothEffect(string Entry, int Replays, HashSet<string> Cards);

    [ThreadStatic] private static bool _resolvingBurn;

    private static void InstallPowerEffects(Harmony harmony)
    {
        Patch(harmony, typeof(HotCombatEngine), "DispatchSinglePowerHook", prefix: nameof(DispatchCompatPower));
        Patch(harmony, typeof(HotMonsters), "ClearCardAffliction", postfix: nameof(RestorePrismTaint));
        Patch(harmony, typeof(HotCombatEngine), "TryResolvePowerPreHooksAndArtifact", prefix: nameof(BlockEnemyStrengthLoss), postfix: nameof(DoublePlayerStrengthGain));
        // The small DispatchHooks wrapper is inlined at some call sites.
        Patch(harmony, typeof(HotCombatEngine), "DispatchHooksCore",
            prefix: nameof(RecordVoltaicChannel), postfix: nameof(DispatchPowerEffects));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.GainStars), postfix: nameof(ApplyUnsealedThroneOnGain));
        Patch(harmony, typeof(HotRegentNecro), nameof(HotRegentNecro.SummonOsty), postfix: nameof(ApplyBoneGuard));
        Patch(harmony, typeof(HotMonsters), "PurgeReclaimedEnemySlotState", postfix: nameof(ClearReclaimedFinalFormProc));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ExecuteCardEffects), prefix: nameof(ExecuteCompatCardEffects));
    }

    private static void AddPowerEffectRules(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        var capture = _capture!;
        PowerEffects powers = capture.Effects.Powers;
        if (powers.KingdomArmy is { } army)
            DefineKingdomArmy(ctx, army);
        if (powers.SendThemIn is { } send)
            DefineMinionGeneration(ctx, send, HotHookMask.BeforeHandDraw);
        if (powers.UniversalScope is { } scope)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == scope.Entry);
            if (index < 0)
                throw Unsupported("Universal Scope definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, scope.Entry, HotHookMask.AfterCardPlayed, true);
            int slot = activeRelics.First(relic => relic.RelicDefId == index).StateSlot;
            powers = powers with { UniversalScope = scope with { Slot = slot } };
        }
        if (powers.EnemyFeyMagic)
        {
            ctx.EnsurePowerDef(ModelDb.Power<ShrinkPower>());
            ctx.EnsurePowerDef(ModelDb.Power<NoDrawPower>());
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_FEY_MAGIC", HotHookMask.AfterDamageGiven | HotHookMask.BeforeSideTurnStart, 0);
            if (capture.Modifier!.CombatTracking.FeyMagicPendingNoDrawPlayers.TryGetValue(hot.Player.CombatId, out uint source))
                hot.RelicStates[slot] = new HotRelicState { Current = 1, PreviousOrAux = unchecked((int)source) };
            powers = powers with { FeyMagicSlot = slot };
        }
        if (powers.CircleOfDeath is { } circle)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == circle.Entry);
            if (index < 0)
                throw Unsupported("Circle of Death definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, circle.Entry,
                HotHookMask.AfterBlockGained | HotHookMask.AfterHeal, true);
        }
        if (powers.CeremonialStrength > 0)
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        if (powers.ToadThorns > 0)
            powers = AddSpinyToadRules(ctx, ref hot, activeRelics, activeRelicDefIds, capture, powers);
        if (powers.InspectLimit > 0)
            powers = powers with { InspectSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_I_LOOK_CLOSELY", HotHookMask.ShouldDraw, powers.InspectPrevented) };
        if (powers.SwordEvokeFocus != null)
            EnsureSwordPowerDefs(ctx);
        if (powers.FeastTier > 0)
            powers = AddFeastState(ctx, ref hot, activeRelics, activeRelicDefIds, capture, powers);
        if (powers.BorrowedTimeUpgradeEntry is { } borrowedTime)
        {
            // This synthetic slot records the debuff amount before the play, including replays.
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_BORROWED_TIME", HotHookMask.BeforeCardPlayed | HotHookMask.AfterCardPlayed, 0);
            powers = powers with { BorrowedTimeSlot = slot };
            ctx.EnsurePowerDef(ModelDb.Power<BorrowedTimePower>());
        }
        if (powers.EnemyDoomsday > 0)
            ctx.EnsurePowerDef(ModelDb.Power<DisintegrationPower>());
        if (powers.CrashLandingUpgrade)
            ctx.EnsureCanonicalCardDef(ModelDb.Card<CollisionCourse>());
        if (powers.PlayerManipulateRealityEntry is { } manipulateReality)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == manipulateReality);
            if (index < 0)
                throw Unsupported("Manipulate Reality definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, manipulateReality, HotHookMask.AfterCardGenerated, false);
        }
        if (powers.RoyaltiesUpgradeEntry != null)
            ctx.EnsurePowerDef(ModelDb.Power<RoyaltiesPower>());
        if (powers.Misery != null)
        {
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
            ctx.EnsurePowerDef(ModelDb.Power<DexterityPower>());
        }
        if (powers.MiseryRuneEntry is { } misery)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == misery);
            if (index < 0)
                throw Unsupported("Upgrade: Misery definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, misery, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.BigKnife)
            DefineBigKnife(ctx);
        if (powers.PunchConstructMoves != null)
            ctx.EnsurePowerDef(ModelDb.Power<ArtifactPower>());
        if (powers.MechaKnightMoves != null)
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Burn>());
        if (powers.ChomperDazed > 0)
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Dazed>());
        if (powers.EntomancerHpMultiplier.HasValue)
        {
            ctx.EnsurePowerDef(ModelDb.Power<PersonalHivePower>());
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Dazed>());
        }
        if (powers.FossilSuck > 0)
            ctx.EnsurePowerDef(ModelDb.Power<SuckPower>());
        if (powers.TestSubjectPainfulStabs > 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<PainfulStabsPower>());
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Wound>());
        }
        if (powers.TestSubjectEnrage > 0)
            ctx.EnsurePowerDef(ModelDb.Power<EnragePower>());
        if (powers.Hopper is { } hopper)
            AddHopperState(ctx, ref hot, activeRelics, activeRelicDefIds, capture.Modifier!, hopper);
        if (powers.EnemyChargeUp || powers.EnemyBadTaste || powers.EnemyDeathWarrant || powers.CourageTier > 0)
            _canonicalPowers ??= ModelDb.AllPowers.ToDictionary(power => power.Id.Entry, StringComparer.Ordinal);
        if (powers.EnemyChargeUp)
        {
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_ENEMY_CHARGE_UP", HotHookMask.AfterPowerAmountChanged, 0);
            ctx.EnsurePowerDef(ModelDb.Power<VigorPower>());
        }
        if (powers.EnemySpinToWin)
        {
            ctx.EnsurePowerDef(ModelDb.Power<EnergyNextTurnPower>());
            ctx.EnsurePowerDef(ModelDb.Power<DrawCardsNextTurnPower>());
        }
        if (powers.GrowingStronger is { } stronger)
            DefineGrowingStronger(ctx, stronger);
        if (powers.EnemyOwl || powers.EnemyGlobeHead || powers.EnemySolidTimeAmount > 0)
            powers = DefineOwlAndGlobeHeadPowers(ctx, powers);
        if (powers.PlayerEightPennyEntry is { } gate)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == gate);
            if (index < 0)
                throw Unsupported("Eight-Penny Gate definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, gate,
                HotHookMask.ModifyCardPlayCount | HotHookMask.ModifyCardPlayResultLocation, false);
        }
        if (powers.PermanentDeckCount >= 0)
            powers = powers with { PermanentDeckSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_PERMANENT_DECK_COUNT", HotHookMask.None, powers.PermanentDeckCount) };
        if (powers.VampireCrawlerEntry is { } vampire)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == vampire);
            if (index < 0)
                throw Unsupported("Vampire Crawler definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, vampire,
                HotHookMask.AfterCardPlayed | HotHookMask.ModifyCardPlayResultLocation, false);
        }
        if (powers.MyriadSwordsEntry is { } myriad)
        {
            ctx.EnsureCanonicalCardDef(ModelDb.Card<SovereignBlade>());
            int index = ctx.Relics.FindIndex(def => def.Entry == myriad);
            if (index < 0)
                throw Unsupported("Myriad Swords Return definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, myriad, HotHookMask.AfterShuffle, false);
        }
        if (powers.TriPrism is { } prism)
            powers = powers with { TriPrism = DefineTriPrism(ctx, activeRelics, prism) };
        if (powers.PlayerJeweledGauntlet is { } gauntlet)
            DefinePlayerJeweledGauntlet(ctx, gauntlet);
        if (powers.StormUpgrade)
            ctx.EnsureOrbDef(ModelDb.Orb<MegaCrit.Sts2.Core.Models.Orbs.LightningOrb>());
        if (powers.EnemySkulkingColony)
            ctx.EnsurePowerDef(ModelDb.Power<HardenedShellPower>());
        if (powers.LivingFogSkills >= 0)
            powers = powers with { LivingFogSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_LIVING_FOG", HotHookMask.BeforeCardPlayed, powers.LivingFogSkills) };
        if (powers.ArcanePunch is { } punch)
            DefineArcanePunch(ctx, punch);
        if (powers.Rekindle is { } rekindle)
            DefineRekindle(ctx, rekindle);
        if (powers.TankEngine)
            powers = powers with { TankEngineSlot = AddTankEngineState(ctx, ref hot, activeRelics, activeRelicDefIds, capture.Modifier!) };
        if (powers.DefendUpgrade || powers.StrikeUpgrade)
            EnableStarterUpgrades(ctx, powers);
        if (powers.EnemySerpentsFang > 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<PoisonPower>());
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, "HEXTECH_COMPAT_SERPENTS_FANG",
                HotHookMask.AfterDamageGiven, 0);
        }
        if (powers.EnemyBasicsLimit > 0)
            powers = powers with { EnemyBasicsSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_ENEMY_BACK_TO_BASICS", HotHookMask.BeforeSideTurnStart | HotHookMask.AfterCardPlayed, powers.EnemyBasicsPlays) };
        if (powers.Feed is { } feed)
            AddFeedState(ctx, ref hot, activeRelics, activeRelicDefIds, feed);
        if (powers.KingForgers is { } forgers)
            DefineKingForgers(ctx, forgers);
        if (powers.MyShiniesEntry is { } shinies)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == shinies);
            if (index < 0)
                throw Unsupported("Upgrade: My Shinies definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, shinies, HotHookMask.AfterDamageGiven, false);
        }
        if (powers.EnemySwiftThreshold > 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<ArtifactPower>());
            powers = powers with { EnemySwiftSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_ENEMY_SWIFT_AND_SAFE", HotHookMask.AfterCardDrawn, powers.EnemySwiftDraws) };
        }
        if (powers.HittingStrideEntry is { } stride)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == stride);
            if (index < 0)
                throw Unsupported("Hitting Stride definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, stride, HotHookMask.AfterSideTurnStart, false);
            ctx.EnsurePowerDef(ModelDb.Power<AimPower>());
        }
        if (powers.SummonForge != null || powers.NecrobinderForge != null)
            ctx.EnsurePowerDef(ModelDb.Power<DieForYouPower>());
        if (powers.UnbrokenSong is { } song)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == song.Entry);
            if (index < 0)
                throw Unsupported("Unbroken Song definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, song.Entry,
                HotHookMask.AfterCardPlayed | HotHookMask.AfterSideTurnStart, true);
            ctx.EnsurePowerDef(ModelDb.Power<StretchPower>());
        }
        if (powers.WarmogsThreshold > 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<PlatingPower>());
            powers = powers with { WarmogsSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_WARMOGS_SPIRIT", HotHookMask.AfterCardDrawn, powers.WarmogsDraws) };
        }
        if (powers.NightstalkingDraws >= 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<SlipperyPower>());
            powers = powers with { NightstalkingSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_NIGHTSTALKING", HotHookMask.AfterCardDrawn, powers.NightstalkingDraws) };
        }
        if (powers.UnsealedThrone is { } throne)
            DefineUnsealedThrone(ctx, throne);
        if (powers.GalacticGift is { } gift)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == gift.Entry);
            if (index < 0 || gift.Threshold <= 0)
                throw Unsupported("Galactic Gift definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, gift.Entry, HotHookMask.AfterStarsSpent, false);
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_GALACTIC_GIFT", HotHookMask.None, gift.Spent);
            powers = powers with { GalacticGift = gift with { Slot = slot } };
        }
        if (powers.RallyingCallEntry is { } rallying)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == rallying);
            if (index < 0)
                throw Unsupported("Rallying Call definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, rallying, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.VenerateUpgradeEntry is { } venerate)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == venerate);
            if (index < 0)
                throw Unsupported("Upgrade: Venerate definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, venerate, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.HeavenlyDrillEntry is { } drill)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == drill);
            if (index < 0)
                throw Unsupported("Upgrade: Heavenly Drill definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, drill, HotHookMask.AfterCardPlayed, false);
        }
        bool twiceThrice = (capture.Effects.Enemy & EnemyEffects.TwiceThrice) != 0;
        if (twiceThrice || powers.EnemyLightEmUp)
        {
            int period = twiceThrice ? (powers.EnemyLightEmUp ? 12 : 3) : 4;
            var modifier = capture.Modifier!;
            ulong playerId = modifier.ActiveRunState!.Players[0].NetId;
            int attacks = modifier.CombatTracking.PlayerAttackCardsPlayedThisTurn.GetValueOrDefault(playerId);
            powers = powers with
            {
                EnemyAttackCostPeriod = period,
                EnemyAttackCostSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                    "HEXTECH_COMPAT_ENEMY_ATTACK_COST", HotHookMask.AfterCardPlayed | HotHookMask.BeforeSideTurnStart,
                    attacks % period),
            };
        }
        if (powers.GrandFinale)
            AllowGrandFinaleWithDrawPile(ctx);
        if ((capture.Effects.Enemy & EnemyEffects.InfestedPrism) != 0)
            powers = DefineInfestedPrism(ctx, powers);
        if (powers.ShrinkRayEntry is { } ray)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == ray);
            if (index < 0)
                throw Unsupported("Shrink Ray definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, ray, HotHookMask.AfterDamageGiven, false);
            ctx.EnsurePowerDef(ModelDb.Power<ShrinkPower>());
        }
        if (powers.GardenerPercent > 0)
            ctx.EnsurePowerDef(ModelDb.Power<SkittishPower>());
        if (powers.MyteCards > 0)
        {
            if (activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Upgrade: Myte requires a solver hook slot");
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_MYTE", HotHookMask.BeforeSideTurnStart, false));
            activeRelics.Add(new HotActiveRelic(id, byte.MaxValue));
            activeRelicDefIds.Add(id);
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Toxic>());
        }
        if (powers.VigorForgeEntry is { } vigor)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == vigor);
            if (index < 0)
                throw Unsupported("Vigor Forger definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, vigor, HotHookMask.AfterPlayerTurnStartEarly, false);
            ctx.EnsurePowerDef(ModelDb.Power<VigorPower>());
        }
        if (powers.CorpseExplosionEntry is { } corpseExplosion)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == corpseExplosion);
            if (index < 0)
                throw Unsupported("Corpse Explosion definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, corpseExplosion, HotHookMask.AfterDeath, false);
            ctx.EnsurePowerDef(ModelDb.Power<PoisonPower>());
        }
        if ((capture.Effects.Enemy & EnemyEffects.PhrogParasite) != 0)
        {
            if (activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Upgrade: Phrog Parasite requires a solver hook slot");
            ushort id = checked((ushort)ctx.Relics.Count);
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_PHROG_PARASITE", HotHookMask.AfterDamageGiven, false));
            activeRelics.Add(new HotActiveRelic(id, byte.MaxValue));
            activeRelicDefIds.Add(id);
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Infection>());
        }
        if (powers.ProteinShakeDelayed is { } delayed)
            powers = powers with { ProteinShakeSlot = AddProteinShakeState(ctx, ref hot,
                activeRelics, activeRelicDefIds, delayed) };
        if (powers.PlayerSpeedDemonEntry is { } speedDemon)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == speedDemon);
            if (index < 0)
                throw Unsupported("Speed Demon definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, speedDemon,
                HotHookMask.BeforeSideTurnStart | HotHookMask.AfterDamageGiven, true);
        }
        if (powers.OminousPactEntry is { } pact)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == pact);
            if (index < 0)
                throw Unsupported("Ominous Pact definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, pact, HotHookMask.AfterPowerAmountChanged, false);
            ctx.EnsurePowerDef(ModelDb.Power<DieForYouPower>());
        }
        if (powers.FuriousGlareEntry is { } glare)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == glare);
            if (index < 0)
                throw Unsupported("Furious Glare definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, glare, HotHookMask.AfterPowerAmountChanged, false);
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        }
        if (powers.EnemyMasterOfDuality)
            powers = DefineEnemyMasterOfDuality(ctx, powers);
        if (powers.ImmortalBoneEntry is { } bone)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == bone);
            if (index < 0)
                throw Unsupported("Immortal Bone definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, bone, HotHookMask.None, false);
        }
        if (powers.MasterOfDualityEntry is { } duality)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == duality);
            if (index < 0)
                throw Unsupported("Master of Duality definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, duality,
                HotHookMask.ModifyDamageAdditive | HotHookMask.ModifyBlockAdditive, false);
        }
        if ((capture.Effects.Enemy & EnemyEffects.Queen) != 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<ChainsOfBindingPower>());
            powers = powers with { QueenSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_QUEEN", HotHookMask.BeforeSideTurnStart, powers.QueenConsumed ? 1 : 0) };
        }
        if (powers.BladeWaltzEntry != null)
            ctx.EnsurePowerDef(ModelDb.Power<IntangiblePower>());
        if (powers.TrickMagic)
            powers = AddTrickMagicRules(ctx, powers);
        if (powers.PlayerSingularityAI is { } playerSingularity)
            powers = powers with { PlayerSingularityAI = DefinePlayerSingularityAI(ctx, playerSingularity) };
        if (powers.BlankCheck is { } blankCheck)
            powers = powers with { BlankCheck = DefineBlankCheck(ctx, blankCheck) };
        if (powers.PlayerMindOverMatter is { } playerMind)
            DefinePlayerMindOverMatter(ctx, ref hot, activeRelics, activeRelicDefIds, playerMind);
        if (powers.DuffsVintageEntry is { } vintage)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == vintage);
            if (index < 0)
                throw Unsupported("Duff's Vintage definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, vintage, HotHookMask.BeforeTurnEnd, false);
        }
        if (powers.TauntEntry is { } taunt)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == taunt);
            if (index < 0)
                throw Unsupported("Taunt definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, taunt, HotHookMask.AfterPowerAmountChanged, false);
        }
        if (powers.BodyguardUpgradeEntry is { } bodyguard)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == bodyguard);
            if (index < 0)
                throw Unsupported("Upgrade: Bodyguard definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, bodyguard, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.BrandEntry is { } brand)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == brand);
            if (index < 0)
                throw Unsupported("Upgrade: Brand definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, brand, HotHookMask.AfterCardPlayed, true);
            powers = powers with { BrandSlots = activeRelics.Where(relic => relic.RelicDefId == index)
                .Select(relic => relic.StateSlot).ToArray() };
        }
        if (powers.SoulUpgradeEntry is { } soulUpgrade)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == soulUpgrade);
            if (index < 0)
                throw Unsupported("Upgrade: Soul definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, soulUpgrade, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.EurekaEntry is { } eureka)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == eureka);
            if (index < 0)
                throw Unsupported("Eureka definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, eureka, HotHookMask.ModifyMaxEnergy, false);
        }
        if (powers.PreparedForgeEntry is { } prepared)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == prepared);
            if (index < 0)
                throw Unsupported("Prepared Forger definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, prepared, HotHookMask.ModifyHandDraw, false);
        }
        if (powers.MadScientist is { } scientist)
            DefineMadScientist(ctx, scientist);
        if (powers.AutomatonContractEntry is { } automatonContract)
            DefineAutomatonContract(ctx, automatonContract, powers.AutomatonConvertsOrbs);
        if (UsesOrbOverflow(powers))
            CaptureOrbOverflow(ctx, ref hot);
        if (powers.HappyAccident is { } accident)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == accident.Entry);
            if (index < 0)
                throw Unsupported("Happy Accident definition could not be captured");
            // The player turn-start pass dispatches it directly in relic order.
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, accident.Entry, HotHookMask.None, true);
        }
        if (powers.OrbSymbiosis is { } symbiosis)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == symbiosis.Entry);
            if (index < 0)
                throw Unsupported("Orb Symbiosis definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, symbiosis.Entry, HotHookMask.AfterOrbChanneled, false);
        }
        if (powers.ClawUpgradeEntry is { } claw)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == claw);
            if (index < 0)
                throw Unsupported("Upgrade: Claw definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, claw, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.ViolentChordEntry is { } chord)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == chord);
            if (index < 0)
                throw Unsupported("Upgrade: Violent Chord definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, chord, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.VineShamblerInterval > 0)
        {
            ctx.EnsurePowerDef(ModelDb.Power<TangledPower>());
            powers = powers with { VineShamblerSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_VINE_SHAMBLER", HotHookMask.BeforeSideTurnStart, powers.VineShamblerConsumed ? 1 : 0) };
        }
        if (powers.SlimedBerserkerCards > 0)
        {
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Slimed>());
            powers = powers with { SlimedBerserkerSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_SLIMED_BERSERKER", HotHookMask.BeforeSideTurnStart, powers.SlimedBerserkerConsumed ? 1 : 0) };
        }
        if (powers.LeafSlimeInterval > 0)
        {
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Slimed>());
            powers = powers with { LeafSlimeSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                "HEXTECH_COMPAT_LEAF_SLIME", HotHookMask.BeforeSideTurnStart, powers.LeafSlimeConsumed ? 1 : 0) };
        }
        if (powers.MixedFeelingsEntry is { } mixedFeelings)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == mixedFeelings);
            if (index < 0)
                throw Unsupported("Mixed Feelings definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, mixedFeelings, HotHookMask.AfterCardGenerated, false);
            ctx.EnsureCanonicalCardDef(ModelDb.Card<Joy>());
        }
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
        if (powers.SomethingFromNothing is { } something)
            DefineSomethingFromNothing(ctx, something);
        if (powers.ThoughtOverwrite is { } overwrite)
            DefineThoughtOverwrite(ctx, overwrite);
        if (powers.DoubleExistenceEntry is { } doubleExistence)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == doubleExistence);
            if (index < 0)
                throw Unsupported("Double Existence definition could not be captured");
            ctx.EnsurePowerDef(ModelDb.Power<EchoFormPower>());
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, doubleExistence, HotHookMask.BeforeTurnEnd, false);
        }
        if (powers.GiantSerpentsFang is { } fang)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == fang.Entry);
            if (index < 0)
                throw Unsupported("Giant Serpent's Fang definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, fang.Entry, HotHookMask.AfterDamageGiven, false);
        }
        if (powers.PlayerBloodthirstEntry is { } bloodthirst)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == bloodthirst);
            if (index < 0)
                throw Unsupported("Bloodthirst definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, bloodthirst, HotHookMask.AfterDamageGiven, false);
        }
        if (powers.PlayerTanksShieldEntry is { } shield)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == shield);
            if (index < 0)
                throw Unsupported("Tanks' Shield definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, shield, HotHookMask.AfterCardPlayed, false);
        }
        if (powers.PlayerGoldrendEntry is { } goldrend)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == goldrend);
            if (index < 0)
                throw Unsupported("Goldrend definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, goldrend, HotHookMask.AfterDamageGiven, false);
        }
        if (powers.BashUpgradeEntry is { } bash)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == bash);
            if (index < 0)
                throw Unsupported("Upgrade: Bash definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, bash, HotHookMask.AfterCardPlayed, false);
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        }
        if (powers.GroundedEntry is { } grounded)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == grounded);
            if (index < 0)
                throw Unsupported("Grounded definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, grounded, HotHookMask.BeforeTurnEnd, false);
        }
        if (powers.HeldShotEntry is { } heldShot)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == heldShot);
            if (index < 0)
                throw Unsupported("Held Shot definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, heldShot, HotHookMask.BeforeTurnEnd, false);
        }
        if (powers.ScaredStiff is { } scared)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == scared.Entry);
            if (index < 0)
                throw Unsupported("Scared Stiff definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, scared.Entry, HotHookMask.BeforeTurnEnd, true);
        }
        if (powers.LifeFlow is { } flow)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == flow.Entry);
            if (index < 0)
                throw Unsupported("Life Flow definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, flow.Entry, HotHookMask.AfterCardExhausted, false, canHealPlayer: true);
        }
        if (powers.PactsEndUpgrade is { } pactsEnd)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == pactsEnd.Entry);
            if (index < 0)
                throw Unsupported("Upgrade: Pact's End definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, pactsEnd.Entry, HotHookMask.ModifyDamageAdditive, false);
        }
        if (powers.ColorDiscovery is { } discovery)
            powers = powers with { ColorDiscovery = DefineColorDiscovery(ctx, discovery) };
        if (powers.PlayerGiantSlayer is { } slayer)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == slayer.Entry);
            if (index < 0)
                throw Unsupported("Giant Slayer definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, slayer.Entry, HotHookMask.ModifyHandDraw, false);
        }
        if (powers.HunterContractEntry is { } hunter)
            DefineHunterContract(ctx, hunter);
        if (powers.NecrobinderContractEntry is { } contract)
            DefineNecrobinderContract(ctx, contract);
        if (powers.EnemyOminousPact)
            powers = powers with { EnemyDoomDefId = ctx.EnsurePowerDef(ModelDb.Power<DoomPower>()) };
        if (powers.EnemyCorrosion)
            ctx.EnsurePowerDef(ModelDb.Power<FrailPower>());
        if (powers.EnemyShrinkRay)
            powers = powers with { EnemyShrinkDefId = ctx.EnsurePowerDef(ModelDb.Power<ShrinkPower>()) };
        if (powers.VoltaicHistory is { } history)
            powers = powers with { VoltaicSlot = AddVoltaicHistory(ctx, ref hot, activeRelics, activeRelicDefIds, history) };
        if ((capture.Effects.Enemy & (EnemyEffects.BloodPact | EnemyEffects.EscapePlan | EnemyEffects.Tormentor | EnemyEffects.Porcupine | EnemyEffects.Repulsor)) != 0
            || powers.MountainSoul || powers.SpeedDemonBlockPercent > 0m || powers.DevilsDanceHealPercent > 0m
            || powers.CourageTier > 0 || powers.DawnRegenPercent > 0m || powers.EnemyClownCollege)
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
        if (powers.PrecisionEntry != null)
            ctx.EnsurePowerDef(ModelDb.Power<FocusPower>());
        if (powers.EnemyBranch is { } enemyBranch)
            powers = powers with { EnemyBranch = AddEnemyCorruptedBranchRules(ctx, ref hot, activeRelics, activeRelicDefIds, enemyBranch) };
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
        }
        if (powers.PlayerDualWieldEntry is { } dualWield)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == dualWield);
            if (index < 0)
                throw Unsupported("Player Dual Wield definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, dualWield, HotHookMask.ModifyCardPlayCount, false);
        }
        if (powers.InfernalConduitEntry is { } conduit)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == conduit);
            if (index < 0)
                throw Unsupported("Infernal Conduit definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, conduit,
                HotHookMask.AfterDamageGiven | HotHookMask.BeforeTurnEnd | HotHookMask.AfterPlayerTurnStartEarly, true);
        }
        if (powers.BurnEntry != null || powers.InfernalConduitEntry != null || powers.EnemyFirebrand
            || (capture.Effects.Enemy & EnemyEffects.Tormentor) != 0)
        {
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

        if ((capture.Effects.Enemy & (EnemyEffects.FrostWraith | EnemyEffects.AncientStatue)) != 0)
        {
            if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
                throw Unsupported("Temporary Slow requires a solver state slot");
            byte slot = hot.RelicStateCount++;
            hot.RelicStates[slot].Current = hot.RoundNumber;
            ushort id = checked((ushort)ctx.Relics.Count);
            HotHookMask hooks = HotHookMask.BeforeSideTurnStart;
            if (powers.StatueSlow > 0)
                hooks |= HotHookMask.AfterCardPlayed;
            ctx.Relics.Add(CreateBridgeRelic(id, "HEXTECH_COMPAT_TEMPORARY_SLOW", hooks, true));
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


        if (powers.CantTouchThis is { } buffer)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == buffer.Entry);
            if (index < 0)
                throw Unsupported("Can't Touch This definition could not be captured");
            ctx.Relics[index] = CreateBridgeRelic((ushort)index, buffer.Entry, HotHookMask.AfterCardPlayed, false);
            powers = powers with { CantTouchThis = buffer with
                { BufferDefId = ctx.EnsurePowerDef(ModelDb.Power<BufferPower>()) } };
        }

        if (powers.HangUpgrade)
            powers = powers with { HangUpgradeDefId = ctx.EnsurePowerDef(ModelDb.Power<HextechHangPower>()) };

        _capture = capture with { Effects = capture.Effects with { Powers = powers } };
    }

    private static void ApplyLatePlayerTurnStartEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch)
    {
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s) || s.Player.CurrentHp <= 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        if (effects.Powers.HastyScribbleHandLimit > s.HandCount)
            HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch,
                effects.Powers.HastyScribbleHandLimit - s.HandCount, fromHandDraw: false);

        if (effects.Powers.AeonglassWithers > 0 && !scratch.NeedsChoice && s.Player.CurrentHp > 0)
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch,
                rules.GetCardDefId(HotCustomCardId.Wither), HotPileKind.Hand, createdByPlayer: false);

        if (effects.Powers.EchoFormOpeningPlay && s.PlayerTurnNumber == 1 && !scratch.NeedsChoice && s.Player.CurrentHp > 0)
            PlayOpeningForm(ref s, ref cold, rules, scratch, HotCustomCardId.EchoForm);
        if (effects.Powers.SerpentFormOpeningPlay && s.PlayerTurnNumber == 1 && !scratch.NeedsChoice && s.Player.CurrentHp > 0)
            PlayOpeningForm(ref s, ref cold, rules, scratch, HotCustomCardId.SerpentForm);
        if (effects.Powers.MythicFormOpeningPlay && s.PlayerTurnNumber == 1 && !scratch.NeedsChoice && s.Player.CurrentHp > 0)
            PlayOpeningForm(ref s, ref cold, rules, scratch, HotCustomCardId.MythicForm);
        if (effects.Powers.VoidFormOpeningPlay && s.PlayerTurnNumber == 1 && !scratch.NeedsChoice && s.Player.CurrentHp > 0)
            PlayOpeningForm(ref s, ref cold, rules, scratch, HotCustomCardId.VoidForm);
    }

    private static void DispatchPowerEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, ref HotHookArgs args, byte phaseMask)
    {
        if (phaseMask == 3 && hook == HotHookMask.BeforeCardPlayed && args.ActorSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? stormEffects)
            && stormEffects.Powers.StormUpgrade)
            _stormLightning = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.StormPower);
        if (phaseMask == 3)
            RefreshPrismTaint(ref s, rules, hook, in args);
        if (phaseMask != 3
            || hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.BeforeTurnEnd or HotHookMask.AfterCardPlayed
                or HotHookMask.AfterDamageGiven or HotHookMask.AfterDamageReceived or HotHookMask.AfterPowerAmountChanged)
            || scratch.NeedsChoice || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        PowerEffects powers = effects.Powers;
        if (hook == HotHookMask.AfterDamageGiven && powers.EnemyVampirismFraction > 0m)
            ApplyEnemyBloodthirst(ref s, ref cold, rules, scratch, in args, powers.EnemyVampirismFraction);
        if (hook == HotHookMask.AfterDamageGiven && (powers.EnemyShrinkRay || powers.EnemyFirebrand || powers.EnemyOminousPact || powers.EnemyCorrosion))
            ApplyEnemyHitPowers(ref s, ref cold, rules, scratch, in args, powers);
        if (hook == HotHookMask.AfterDamageGiven && powers.EnemyBloodthirstFraction > 0m)
            ApplyEnemyBloodthirst(ref s, ref cold, rules, scratch, in args, powers.EnemyBloodthirstFraction);
        if (hook == HotHookMask.AfterDamageGiven && powers.FeyMagicSlot >= 0)
        {
            ApplyEnemyFeyMagic(ref s, ref cold, rules, scratch, hook, in args, powers.FeyMagicSlot);
            if (scratch.NeedsChoice)
                return;
        }
        if (hook == HotHookMask.AfterPowerAmountChanged)
        {
            if ((effects.Enemy & EnemyEffects.Tormentor) != 0)
                ApplyTormentor(ref s, ref cold, rules, scratch, in args, powers);
            if ((powers.EnemyChargeUp || powers.EnemyBadTaste || powers.CourageTier > 0)
                && IsEnemyDebuffReceived(in s, rules, in args))
            {
                if (powers.CourageTier > 0)
                    ApplyEnemyCourage(ref s, ref cold, rules, scratch, args.TargetSlot, powers);
                if (powers.EnemyBadTaste && !scratch.NeedsChoice
                    && _canonicalPowers![rules.Powers[args.PowerDefId].Entry] is not HextechNextTurnDamagePower)
                {
                    int heal = BadTasteEnemyHex.HealAmountFor(s.Enemies[args.TargetSlot - 3].Vital.MaxHp);
                    if (heal > 0)
                        HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, args.TargetSlot, heal);
                }
                if (powers.EnemyChargeUp && !scratch.NeedsChoice)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                        HotPowerId.VigorPower, 1);
            }
            return;
        }
        if (hook == HotHookMask.AfterCardPlayed)
        {
            if (powers.StatueSlow > 0 && args.ActorSlot == 0 && s.Player.CurrentHp > 0)
                ApplyTemporarySlow(ref s, ref cold, rules, scratch, powers, 0, 0, powers.StatueSlow, isCardSource: true);
            return;
        }
        if (hook == HotHookMask.AfterDamageReceived && args.TargetSlot >= 3 && s.CurrentSide == HotCombatSide.Player
            && powers.Hopper is { } hopper)
            PlanHopperTheft(ref s, rules, args.TargetSlot - 3, hopper, preserveExisting: true);
        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Enemy && powers.TankEngineSlot >= 0)
            ApplyTankEngine(ref s, rules, effects);
        DispatchSpinyToad(ref s, ref cold, rules, scratch, hook, args.Side, powers);
        if (powers.PorcupineThorns > 0 && !scratch.NeedsChoice
            && hook is HotHookMask.BeforeTurnEnd or HotHookMask.BeforeSideTurnStart)
            RetirePorcupineThorns(ref s, ref cold, rules, scratch, powers.EnemyDamageSlot);
        if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player && !scratch.NeedsChoice
            && powers.EnemyDuffsVintageThreshold > 0 && s.Player.CurrentHp > 0)
            ApplyEnemyDuffsVintage(ref s, ref cold, rules, powers.EnemyDuffsVintageThreshold);
        if (scratch.NeedsChoice || hook == HotHookMask.BeforeTurnEnd)
            return;
        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player && powers.ProteinShakeSlot >= 0)
            ApplyDelayedProteinShakeBlock(ref s, ref cold, rules, scratch, powers.ProteinShakeSlot);
        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player
            && powers.MiserableFateDivisor > 0)
            ApplyMiserableFate(ref s, ref cold, rules, scratch, powers.MiserableFateDivisor);
        if (powers.EnemyDamageSlot >= 0)
            DispatchEnemyDamageEffects(ref s, ref cold, rules, scratch, hook, in args, effects);
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side == HotCombatSide.Enemy && powers.EnemyDoomsday > 0
                && s.Player.CurrentHp > 0 && !scratch.NeedsChoice)
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, byte.MaxValue,
                    HotPowerId.DisintegrationPower, powers.EnemyDoomsday);
            if (args.Side == HotCombatSide.Enemy && powers.QueenSlot >= 0 && !scratch.NeedsChoice
                && s.RelicStates[powers.QueenSlot].Current == 0 && HextechRoundInterval.IsDue(s.RoundNumber, 2))
            {
                s.RelicStates[powers.QueenSlot].Current = 1;
                // The live callback uses CombatState.PlayerCreatures, which excludes pets.
                if (s.Player.CurrentHp > 0
                    && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.ChainsOfBindingPower) < 3)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF,
                        HotPowerId.ChainsOfBindingPower, 1);
            }
            if (args.Side == HotCombatSide.Enemy && powers.MountainBlockPercent > 0m)
            {
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                {
                    byte slot = s.ActiveEnemyRoster[i];
                    ref readonly HotCreature enemy = ref s.Enemies[slot].Vital;
                    if ((enemy.Flags & HotCreatureFlags.Alive) == 0)
                        continue;

                    int block = HextechEnemyHexContext.FractionOfMaxHp(enemy.MaxHp, powers.MountainBlockPercent);
                    HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, (byte)(3 + slot), block, isCardBlock: false);
                }
            }
            if (args.Side != HotCombatSide.Player)
                return;
            if (powers.SlimedBerserkerSlot >= 0 && s.RoundNumber == 1
                && s.RelicStates[powers.SlimedBerserkerSlot].Current == 0 && s.Player.CurrentHp > 0)
            {
                s.RelicStates[powers.SlimedBerserkerSlot].Current = 1;
                ushort slimed = rules.GetCardDefId(HotCustomCardId.Slimed);
                for (int i = 0; i < powers.SlimedBerserkerCards && !scratch.NeedsChoice; i++)
                    HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, slimed,
                        HotPileKind.Discard, dstOffset: 0, createdByPlayer: false);
            }
            if (powers.LeafSlimeSlot >= 0 && !scratch.NeedsChoice && s.RelicStates[powers.LeafSlimeSlot].Current == 0
                && HextechRoundInterval.IsDue(s.RoundNumber, powers.LeafSlimeInterval))
            {
                s.RelicStates[powers.LeafSlimeSlot].Current = 1;
                if (s.Player.CurrentHp > 0)
                    HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch,
                        rules.GetCardDefId(HotCustomCardId.Slimed), HotPileKind.Discard, dstOffset: 0, createdByPlayer: false);
            }
            if (powers.SingularityAI is { } singularity && s.Player.CurrentHp > 0)
                ApplySingularityAI(ref s, ref cold, rules, scratch, singularity);
            if (powers.MyteCards > 0 && s.Player.CurrentHp > 0)
            {
                ushort toxic = rules.GetCardDefId(HotCustomCardId.Toxic);
                for (int i = 0; i < powers.MyteCards && !scratch.NeedsChoice; i++)
                {
                    HotPileKind pile = s.MaxHandSize > 0 && s.HandCount >= s.MaxHandSize
                        ? HotPileKind.Discard : HotPileKind.Hand;
                    HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, toxic,
                        pile, dstOffset: 0, createdByPlayer: false);
                }
            }
            if (powers.FinalFormSlot >= 0)
                s.RelicStates[powers.FinalFormSlot].Current = 0;
            if (powers.FrostSlot >= 0)
                AdvanceTemporarySlow(ref s, ref cold, rules, scratch, powers, (effects.Enemy & EnemyEffects.FrostWraith) != 0);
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
            if (powers.VineShamblerSlot >= 0 && !scratch.NeedsChoice && s.Player.CurrentHp > 0
                && s.RelicStates[powers.VineShamblerSlot].Current == 0
                && HextechRoundInterval.IsDue(s.RoundNumber, powers.VineShamblerInterval))
            {
                s.RelicStates[powers.VineShamblerSlot].Current = 1;
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, byte.MaxValue,
                    HotPowerId.TangledPower, 1);
            }
            return;
        }

        if (hook == HotHookMask.AfterDamageGiven && powers.EnemySerpentsFang > 0 && args.ActorSlot >= 3
            && args.TargetSlot < 3 && args.UnblockedDamage > 0
            && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            && HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp > 0)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.ActorSlot,
                HotPowerId.PoisonPower, powers.EnemySerpentsFang, isCardSource: args.CardDefId != 0);

        if (hook == HotHookMask.AfterDamageGiven && (effects.Enemy & EnemyEffects.Goldrend) != 0
            && args.ActorSlot >= 3 && args.TargetSlot == 0 && args.UnblockedDamage > 0 && s.Player.CurrentHp > 0
            && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot))
            s.Gold = Math.Max(0, s.Gold - 20);

        if (hook == HotHookMask.AfterDamageGiven && powers.FinalFormSlot >= 0)
            ApplyFinalForm(ref s, ref cold, rules, scratch, ref args, powers);
        if (hook == HotHookMask.AfterDamageGiven && (effects.Enemy & EnemyEffects.PhrogParasite) != 0
            && args.ActorSlot >= 3 && args.TargetSlot == 0 && args.UnblockedDamage > 0 && s.Player.CurrentHp > 0
            && !scratch.NeedsChoice && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot))
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch,
                rules.GetCardDefId(HotCustomCardId.Infection), HotPileKind.Discard, dstOffset: 0, createdByPlayer: false);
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
                && s.Enemies[args.TargetSlot - 3].Vital.MaxHp < 10_000_000)
                GrantHextechGold(ref s, ref cold, rules, scratch, (decimal)args.Amount * powers.GoldPerDamage, powers);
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
        if (def.PowerId == HotPowerId.RollingBoulderPower && hook == HotHookMask.AfterSideTurnStart
            && ApplyEarthAwakensRoll(ref s, ref cold, rules, scratch, powerIdx, def.DefId))
            return false;
        if (def.PowerId == HotPowerId.RagePower && hook == HotHookMask.AfterTurnEnd
            && s.Powers[powerIdx].OwnerSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? rageEffects)
            && rageEffects.Powers.PersistentRage)
            return false;
        if (def.PowerId == HotPowerId.ReflectPower && hook == HotHookMask.AfterSideTurnStart
            && s.Powers[powerIdx].OwnerSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? reflectEffects)
            && reflectEffects.Powers.PersistentReflect)
            return false;
        if (def.PowerId == HotPowerId.StormPower && s.Powers[powerIdx].OwnerSlot == 0
            && hook is HotHookMask.BeforeCardPlayed or HotHookMask.AfterCardPlayed
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? stormEffects)
            && stormEffects.Powers.StormUpgrade)
            return false;
        if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Player
            && def.PowerId == HotPowerId.OblivionPower && s.Powers[powerIdx].ApplierSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? oblivionEffects)
            && oblivionEffects.Powers.PersistentOblivion)
            return false;
        if (def.PowerId == HotPowerId.CorrosiveWavePower && hook == HotHookMask.AfterTurnEnd
            && s.Powers[powerIdx].OwnerSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? corrosiveEffects)
            && corrosiveEffects.Powers.CorrosiveWaveUpgrade)
            return false;
        if (def.PowerId == HotPowerId.PaperCutsPower && hook == HotHookMask.AfterDamageGiven && !args.IsPoweredAttack
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? paperEffects)
            && paperEffects.Powers.ScrollOfBiting)
            return false;
        if (def.PowerId == HotPowerId.SlipperyPower && ApplyHextechSlippery(ref s, rules, hook, powerIdx, in args))
            return false;
        if (DispatchOwlAndGlobeHeadPower(ref s, ref cold, rules, scratch, hook, powerIdx, def, ref args))
            return false;
        if (DispatchPrismPower(ref s, ref cold, rules, scratch, hook, powerIdx, def, in args))
            return false;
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
        if (RetireEnemyDualityLoss(ref s, ref cold, rules, scratch, hook, powerIdx, def, in args))
            return false;
        ResolveBurnPower(ref s, ref cold, rules, scratch, hook, powerIdx, def, ref args);
        return true;
    }

    private static void DoublePlayerStrengthGain(HotRules rules, byte ownerSlot, HotPowerId pid, ref int __result)
    {
        // This is the resolved amount after the outgoing modifiers. Positive Strength
        // is not subject to Artifact, so the received multiplier can be applied here.
        if (ownerSlot != 0 || pid != HotPowerId.StrengthPower || __result <= 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        for (int i = 0; i < effects.Powers.PlayerReforgedHelmetCount; i++)
            __result = checked(__result * 2);
    }

    private static bool BlockEnemyStrengthLoss(HotRules rules, byte ownerSlot, HotPowerId pid, int amount, ref int __result)
    {
        if (ownerSlot < 3 || pid != HotPowerId.StrengthPower || amount >= 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (effects.Enemy & EnemyEffects.ReforgedHelmet) == 0)
            return true;

        __result = 0;
        return false;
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

    private static void AdvanceTemporarySlow(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, PowerEffects powers, bool frostWraith)
    {
        if (s.Player.CurrentHp <= 0 || s.RelicStates[powers.FrostSlot].Current == s.RoundNumber)
            return;
        s.RelicStates[powers.FrostSlot].Current = s.RoundNumber;

        bool due = frostWraith && HextechRoundInterval.IsDue(s.RoundNumber, FrostWraithEnemyHex.TurnsNeeded);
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

            if (due)
                ApplyTemporarySlow(ref s, ref cold, rules, scratch, powers, slot, 0xFF, FrostWraithEnemyHex.TemporarySlowAmount);
        }
    }

    private static void ApplyTemporarySlow(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, PowerEffects powers, byte target, byte applier, int amount, bool isCardSource = false)
    {
        HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, target, applier, powers.SlowDefId, amount, isCardSource);
        HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, target, applier, powers.TemporarySlowDefId, amount, isCardSource);
    }
}
