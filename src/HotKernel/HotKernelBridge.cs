using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [Flags]
    private enum EnemyEffects : uint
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
    private sealed record RootCapture(HextechMayhemModifier? Modifier, CombatEffects Effects);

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
        InstallSoulAndEnemyEffects(harmony);
        InstallPowerEffects(harmony);
        InstallJeweledGauntlet(harmony);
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
        => model is SwiftAndSafeRune or BigStrengthRune or HeavyHitterRune or TapDanceRune or ForgottenSoulRune
            or BoneGuardRune or FanTheHammerRune or InfiniteLoopRune or DeviantCognitionRune or BurningInterestRune or ExplosionArtRune
            or BlockForge or SummonForthRune or StarsForge or SilverStarsForge or CantTouchThisRune or CorruptedBranchRune
            or UltimateRefreshRune or CoreOverloadRune or VoltaicUpgradeRune or TarotClothRune or ClownCollegeRune
            // Combat entry and BeforeCombatStart effects are already in the live root, even at turn-one setup.
            or BadgeBrothersRune or BeginningAndEndRune or EasyDoesItRune or ForbiddenGrimoireRune or GhostFormRune
            or HardBonesRune or KeystoneHunterRune or MonarchsGazeRune or OverlordBloodArmorRune or StartupRoutineRune
            or SuperBrainRune or SwordsmanshipRune or SymphonyOfWarRune or ThornmailRune or UnmovableMountainRune
            or WizardlyThinkingRune
            or ArrowForge or ArtifactForge or BufferForge or ConstitutionForge or DarkEmbraceForge or DexterityForge
            or DisasterForge or EchoForge or FireworksForge or FleshForge or FocusForge or GoldFocusForge
            or JuggernautForge or NoxiousFumesForge or PlatingForge or PocketForge or PrismaticArtifactForge
            or RegenForge or RitualForge or ShrinkForge or SilverPlatingForge or SilverRecoveryForge or SlipperyForge
            or StrengthForge or ThornsForge or VenomForge or VoidForge
            // Reaper Form uses native first-turn setup before capture.
            or ReaperFormUpgradeRune
            // Acquisition and room rewards leave their resulting models and values in live state.
            or EmbersForge or FortuneForge or GlamForge or GoldLifeForge or GoldScissorsForge or GoldUpgradeForge
            or LifeForge or MomentumForge or ScissorsForge or SoulsPowerForge or SteadyForge or SwiftForge or UpgradeForge
            or AttackDefenseUnityRune or BarbarianWayRune or DiceManiacRune or DonationRune or DoubleVisionRune or ExtremeSpeedRune
            or CarefulSelectionRune or GodslayerRune or GoldCardCustomerRune or GoodLuckRune or HattrickRune
            or HundredRefinementsRune or JinlianBoxRune or MirrorReflectionRune or MobileHomeRune
            or NonupeipeGenerosityRune or OrobasBlessingRune or PortableSleepingBagRune
            or PrismaticEggRune or StatsRune or StatsOnStatsRune or StatsOnStatsOnStatsRune or StokeRune or VakuuMockeryRune;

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
        var powers = new PowerEffects(TrickMagic:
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
                    MonsterHexKind.PandorasBox => EnemyEffects.PandorasBox,
                    MonsterHexKind.LagavulinMatriarch => EnemyEffects.LagavulinMatriarch,
                    MonsterHexKind.Archmage => EnemyEffects.Archmage,
                    MonsterHexKind.DivineIntervention => EnemyEffects.DivineIntervention,
                    MonsterHexKind.BloodPact => EnemyEffects.BloodPact,
                    MonsterHexKind.EscapePlan => EnemyEffects.EscapePlan,
                    MonsterHexKind.CantTouchThis => EnemyEffects.CantTouchThis,
                    MonsterHexKind.FirstAidKit => EnemyEffects.FirstAidKit,
                    _ => throw Unsupported($"enemy Hex {hex}"),
                };
            }

            if ((effects & EnemyEffects.Judicator) != 0)
                judicatorBonus = new HextechEnemyHexContext(modifier).TierValue(MonsterHexKind.Judicator, 0.10m, 0.20m, 0.30m);
            var context = new HextechEnemyHexContext(modifier);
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
            if ((effects & EnemyEffects.StatsOnStatsOnStats) != 0)
            {
                if (state.Enemies.Any(enemy => enemy.Monster is MegaCrit.Sts2.Core.Models.Monsters.TestSubject))
                    throw Unsupported("Stats on Stats on Stats requires Test Subject phase handling");
                statsMultiplier = EnemyAttributeBoostValues.GetMultiplier(MonsterHexKind.StatsOnStatsOnStats, context);
            }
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
                case VoltaicUpgradeRune:
                    powers = powers with { VoltaicHistory = CaptureVoltaicHistory(state.Players[0]) };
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
                case ExplosionArtRune:
                    var explosion = new ExplosionArtEffect(relic.Id.Entry, relic.DynamicVars["TurnStartCards"].IntValue);
                    if (explosionArt != null && explosionArt != explosion)
                        throw Unsupported("Explosion Art copies have different card counts");
                    explosionArt = explosion;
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
                        DragonFruitHp = state.Players[0].Relics.OfType<MegaCrit.Sts2.Core.Models.Relics.DragonFruit>()
                            .Where(fruit => !fruit.IsMelted).Select(fruit => fruit.DynamicVars.MaxHp.IntValue).ToArray(),
                        BurnGoldMultiplier = state.Players[0].Relics.OfType<MegaCrit.Sts2.Core.Models.Relics.BowlerHat>()
                            .Where(hat => !hat.IsMelted)
                            .Aggregate(1m, (multiplier, hat) => multiplier * hat.DynamicVars["GoldIncrease"].BaseValue),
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
        _capture = new RootCapture(modifier,
            new CombatEffects(effects, judicatorBonus, playerDamageMultiplier, heavyHitters, swift,
                tapDanceEntry, mindCost, -1, statsMultiplier, forgottenSoulEntry, mikaelLimit, -1,
                kingSustainPercent, fanTheHammer, omniDragonSoul, -1, infiniteLoop,
                state.Players[0].GetRelic<DeviantCognitionRune>() != null, powers, explosionArt, blockForge, summonForthEntry,
                starsForges.ToArray(), jeweledGauntlet));
    }

    private static bool AllowCapturedModel(AbstractModel? model, string scope)
    {
        if (_capture is not { } capture || model == null)
            return true;

        return scope switch
        {
            "combat_modifier" or "run_modifier" => !ReferenceEquals(model, capture.Modifier),
            "relic" => !IsSupportedRelic(model),
            "card" when model is TrickMagicCard => !capture.Effects.Powers.TrickMagic,
            "power" => model switch
            {
                HextechBurnPower => capture.Effects.Powers.BurnEntry == null,
                HextechBloodPactTemporaryStrengthPower => (capture.Effects.Enemy & EnemyEffects.BloodPact) == 0,
                HextechAttackReplayPower => !capture.Effects.Powers.TrickMagic,
                HextechPlayerSlowPower or HextechTemporarySlowPower =>
                    (capture.Effects.Enemy & EnemyEffects.FrostWraith) == 0,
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

        // First-turn auto-play runs during native setup and is captured once setup finishes.
        if (turn <= 1 && player.GetRelic<ReaperFormUpgradeRune>() != null)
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
        if (capOnlyModifiers || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        bool dealerPresent = HotCombatEngine.IsCreatureSlotValid(in s, dealerSlot);
        if (isPoweredAttack && targetSlot < 3 && effects.Powers.SlowDefId != 0)
        {
            int index = HotCombatEngine.FindPowerIndex(in s, targetSlot, effects.Powers.SlowDefId);
            if (index >= 0)
                __result *= HextechPlayerSlowPower.ResolveDamageMultiplier(s.Powers[index].Amount);
        }
        // The first three slots hold the player and their pets. Cards in the
        // simulated piles belong to the local player, including card damage
        // attributed to an enemy or a missing dealer.
        bool playerSource = dealerSlot < 3 ? dealerPresent : cardIdx >= 0;
        if (targetSlot >= 3 && playerSource && HotCombatEngine.IsCreatureSlotValid(in s, targetSlot))
        {
            __result *= effects.PlayerDamageMultiplier;
            if (effects.FanTheHammer is { Slot: >= 0 } fan && fan.Slot < s.RelicStateCount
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

        if (effects.Enemy == EnemyEffects.None || dealerSlot < 3 || !dealerPresent)
            return;

        __result *= effects.StatsMultiplier;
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

            if (effects.Powers.GripThreshold > 0)
                text.Append(";hextech_grip_threshold=").Append(effects.Powers.GripThreshold);
            if (effects.Powers.TarotCloth is { } tarot)
                text.Append(";hextech_tarot_cloth_replays=").Append(tarot.Replays);
            if (effects.Powers.EnemyDamageSlot >= 0)
                NormalizeEnemyDamageContinuation(text);
            if (effects.Powers.HungerLimit > 0)
                text.Append(";hextech_hunger_limit=").Append(effects.Powers.HungerLimit);
            if (effects.Powers.MatriarchInterval > 0)
                text.Append(";hextech_matriarch_interval=").Append(effects.Powers.MatriarchInterval);
            if (effects.Powers.CoreOverloadEntry != null)
                text.Append(";hextech_core_overload_focus=").Append(effects.Powers.CoreOverloadFocus);
            if (effects.Powers.EnemyFan is { } enemyFan)
            {
                NormalizeEnemyFanContinuation(text);
                text.Append(";hextech_enemy_fan_chance=").Append(enemyFan.Chance);
            }
            if (effects.Powers.CantTouchThis is { } buffer)
                text.Append(";hextech_cant_touch_this=").Append(buffer.MinCost.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(buffer.Buffer);
            if (effects.Powers.BoneGuardMultipliers is { Length: > 0 } boneGuard)
            {
                text.Append(";hextech_bone_guard=");
                foreach (decimal multiplier in boneGuard)
                    text.Append(multiplier.ToString(CultureInfo.InvariantCulture)).Append('/');
            }

            text.Append(";hextech_enemy_effects=").Append((uint)effects.Enemy).Append('/')
                .Append(effects.JudicatorBonus.ToString(CultureInfo.InvariantCulture));
            text.Append(";hextech_player_damage=")
                .Append(effects.PlayerDamageMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                .Append(effects.PlayerHeavyHitterCount);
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
            if (effects.Powers.BurnEntry != null || effects.Powers.VeilStacks != 0)
            {
                text.Append(";hextech_power_effects=").Append(effects.Powers.BurnStacks).Append('/')
                    .Append(effects.Powers.GoldPerDamage).Append('/').Append(effects.Powers.VeilStacks).Append('/')
                    .Append(effects.Powers.BurnGoldMultiplier.ToString(CultureInfo.InvariantCulture));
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
        if (_capture != null && relic is SwiftAndSafeRune or FanTheHammerRune or CorruptedBranchRune)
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
        if (_capture != null && relic is CorruptedBranchRune branch)
            __result = new HotRelicState { Current = branch.SavedGeneratedCardsThisCombat };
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
