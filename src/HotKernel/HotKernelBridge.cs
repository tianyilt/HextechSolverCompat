using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [Flags]
    private enum EnemyEffects : byte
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
    }

    private sealed record SwiftAndSafeEffect(string Entry, short CardsNeeded, short Artifact);
    private sealed record CombatEffects(EnemyEffects Enemy, decimal JudicatorBonus,
        decimal PlayerDamageMultiplier, int PlayerHeavyHitterCount, SwiftAndSafeEffect? SwiftAndSafe,
        string? TapDanceEntry, int MindCost, int MindSlot, decimal StatsMultiplier,
        string? ForgottenSoulEntry, int MikaelLimit, int MikaelSlot, decimal KingSustainPercent);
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
            // These runes resolve during acquisition or in treasure rooms.
            // The stock importer captures the resulting deck, relics, and gold.
            or AttackDefenseUnityRune or BarbarianWayRune or DonationRune or ExtremeSpeedRune
            or GoldCardCustomerRune or JinlianBoxRune or MirrorReflectionRune or MobileHomeRune
            or NonupeipeGenerosityRune or OrobasBlessingRune or PortableSleepingBagRune
            or PrismaticEggRune or VakuuMockeryRune;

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
                    _ => throw Unsupported($"enemy Hex {hex}"),
                };
            }

            if ((effects & EnemyEffects.Judicator) != 0)
                judicatorBonus = new HextechEnemyHexContext(modifier).TierValue(MonsterHexKind.Judicator, 0.10m, 0.20m, 0.30m);
            var context = new HextechEnemyHexContext(modifier);
            if ((effects & EnemyEffects.MindOverMatter) != 0)
                mindCost = context.TierValue(MonsterHexKind.MindOverMatter, 1, 2, 3);
            if ((effects & EnemyEffects.MikaelsBlessing) != 0)
                mikaelLimit = context.TierValue(MonsterHexKind.MikaelsBlessing, 1, 2, 3);
            if ((effects & EnemyEffects.HailToTheKing) != 0)
                kingSustainPercent = context.TierValue(MonsterHexKind.HailToTheKing, 0.03m, 0.05m, 0.08m);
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
        foreach (RelicModel relic in state.Players[0].Relics)
        {
            if (relic.IsMelted)
                continue;

            switch (relic)
            {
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
            }
        }

        _capture = new RootCapture(modifier,
            new CombatEffects(effects, judicatorBonus, playerDamageMultiplier, heavyHitters, swift,
                tapDanceEntry, mindCost, -1, statsMultiplier, forgottenSoulEntry, mikaelLimit, -1, kingSustainPercent));
    }

    private static bool AllowCapturedModel(AbstractModel? model, string scope)
    {
        if (_capture is not { } capture || model == null)
            return true;

        return scope switch
        {
            "combat_modifier" or "run_modifier" => !ReferenceEquals(model, capture.Modifier),
            "relic" => !IsSupportedRelic(model),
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

    private static bool AllowTurnSetup(CombatManager manager, ref Task? task, ref bool __result)
    {
        if (!_ready || manager.DebugOnlyGetState() is not { } state || !HasHextech(state))
            return true;

        // Hextech turn setup uses the live game, including any player choices.
        task = null;
        __result = false;
        return false;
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
        byte targetSlot, int cardIdx, bool capOnlyModifiers, ref decimal __result)
    {
        if (capOnlyModifiers || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        bool dealerPresent = HotCombatEngine.IsCreatureSlotValid(in s, dealerSlot);
        // The first three slots hold the player and their pets. Cards in the
        // simulated piles belong to the local player, including card damage
        // attributed to an enemy or a missing dealer.
        bool playerSource = dealerSlot < 3 ? dealerPresent : cardIdx >= 0;
        if (targetSlot >= 3 && playerSource && HotCombatEngine.IsCreatureSlotValid(in s, targetSlot))
        {
            __result *= effects.PlayerDamageMultiplier;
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
            text.Append(";hextech_enemy_effects=").Append((byte)effects.Enemy).Append('/')
                .Append(effects.JudicatorBonus.ToString(CultureInfo.InvariantCulture));
            text.Append(";hextech_player_damage=")
                .Append(effects.PlayerDamageMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                .Append(effects.PlayerHeavyHitterCount);
            if (effects.MindCost != 0 || effects.StatsMultiplier != 1m || effects.TapDanceEntry != null)
                text.Append(";hextech_extra=").Append(effects.MindCost).Append('/')
                    .Append(effects.StatsMultiplier.ToString(CultureInfo.InvariantCulture)).Append('/')
                    .Append(effects.TapDanceEntry);
            if (effects.ForgottenSoulEntry != null || effects.MikaelLimit != 0 || effects.KingSustainPercent != 0m)
                text.Append(";hextech_soul_enemy=").Append(effects.ForgottenSoulEntry).Append('/')
                    .Append(effects.MikaelLimit).Append('/')
                    .Append(effects.KingSustainPercent.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static void ClassifySwiftAndSafe(RelicModel relic, ref bool isStateful)
    {
        if (_capture != null && relic is SwiftAndSafeRune)
            isStateful = true;
    }

    private static void DefineSwiftAndSafe(List<HotRelicDef> relics)
    {
        if (_capture?.Effects.SwiftAndSafe is not { } swift)
            return;

        int index = relics.FindIndex(definition => definition.Entry == swift.Entry);
        if (index < 0)
            throw Unsupported("Swift and Safe definition could not be captured");

        HotRelicDef definition = relics[index];
        relics[index] = new HotRelicDef
        {
            DefId = definition.DefId,
            Entry = definition.Entry,
            HookMask = HotHookMask.AfterCardDrawn,
            IsStateful = true,
            IsTracked = false,
            CanHealPlayer = false,
            CanGenerateUnknown = false,
            PrimaryValue = swift.CardsNeeded,
            SecondaryValue = swift.Artifact,
        };
    }

    private static void CaptureSwiftAndSafe(RelicModel relic, ref HotRelicState __result)
    {
        if (_capture != null && relic is SwiftAndSafeRune swift)
            __result = new HotRelicState { Current = swift.SavedCardsDrawnThisCombat };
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
