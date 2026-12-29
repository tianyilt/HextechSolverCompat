using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static HotExecScratch? _colorDiscoveryScratch;
    [ThreadStatic] private static ColorDiscoveryEffect? _colorDiscoveryPrompt;

    private static bool HasOpeningColorDiscovery(Player player)
        => player.PlayerCombatState is { TurnNumber: <= 1 }
            && player.GetRelic<ColorDiscoveryRune>() is { IsMelted: false, SavedOfferedThisCombat: false } rune
            && rune.DynamicVars.Cards.IntValue > 0;

    private static string? GetColorDiscoveryPrompt(HotExecScratch scratch, HotChoiceKind kind, PlanChoiceTiming timing)
        => kind == HotChoiceKind.GeneratedCard && timing == PlanChoiceTiming.PlayerTurnStart
            && scratch.NeedsChoice && ReferenceEquals(_colorDiscoveryScratch, scratch)
            && _colorDiscoveryPrompt is { OptionDefIds: { } options } discovery
            && HotCombatEngine.GetPendingGeneratedChoiceOptions().SequenceEqual(options)
            ? discovery.Entry : null;

    private sealed record ColorDiscoveryEffect(string Entry, CardModel[] Options, string[] OptionEntries,
        ushort[]? OptionDefIds = null);
    private sealed record GiantSlayerEffect(string Entry, int Draw, int HpPerStep, decimal DamagePerStep,
        decimal MaxBonus, int Copies = 1);

    private static readonly Func<Player, List<CardModel>> GetColorDiscoveryPool =
        AccessTools.DeclaredMethod(typeof(ColorDiscoveryRune), "GetOtherCharacterCards")
            .CreateDelegate<Func<Player, List<CardModel>>>();

    private static ColorDiscoveryEffect CaptureColorDiscovery(Player owner, ColorDiscoveryRune rune)
    {
        var run = (RunState)owner.RunState;
        List<CardModel> pool = GetColorDiscoveryPool(owner);
        int count = Math.Min(rune.DynamicVars.Cards.IntValue, pool.Count);
        if (count > 16)
            throw Unsupported("Color Discovery exceeds the solver's 16 generated card options");

        var options = new List<CardModel>();
        for (int i = 0; i < count; i++)
        {
            CardModel card = HextechStableRandom.Pick(pool, run, HextechStableRandom.CardKey,
                "color-discovery-option", HextechStableRandom.PlayerKey(owner), "1", i.ToString(),
                HextechStableRandom.CardPileKey(pool));
            options.Add(card);
            pool.RemoveAll(candidate => candidate.Id == card.Id);
        }
        return new(rune.Id.Entry, options.ToArray(), options.Select(card => card.Id.Entry).ToArray());
    }

    private static ColorDiscoveryEffect DefineColorDiscovery(HotRootBuilder.BuilderContext ctx, ColorDiscoveryEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Color Discovery definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.BeforeHandDraw, true);
        return effect with { OptionDefIds = effect.Options.Select(ctx.EnsureCanonicalCardDef).ToArray(), Options = [] };
    }

    private static void ApplyColorDiscovery(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || s.RoundNumber != 1 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ColorDiscovery is not { OptionDefIds: { Length: > 0 } options } discovery)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || s.RelicStates[relic.StateSlot].Current != 0
            || rules.Relics[relic.RelicDefId].Entry != discovery.Entry)
            return;

        HotCombatEngine.SetPendingGeneratedChoiceOptions(options);
        if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, 0, 1, 1, out HotChoiceSelection choice))
        {
            _colorDiscoveryScratch = scratch;
            _colorDiscoveryPrompt = discovery;
            return;
        }

        _colorDiscoveryScratch = null;
        _colorDiscoveryPrompt = null;
        s.RelicStates[relic.StateSlot].Current = 1;
        HotCombatEngine.FlushDeferredPlayerSideTurnStartIfInSetup(ref s, ref cold, rules, scratch);
        if (!options.Contains(choice.CardDefId) || scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
            return;

        HotCard card = CreateFreshCombatCard(ref s, rules.Cards[choice.CardDefId], upgraded: false);
        HotPotions.SetCardFreeThisCombat(ref card, ref cold);
        HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in card, HotPileKind.Hand);
    }

    private static GiantSlayerEffect CaptureGiantSlayer(GiantSlayerRune rune)
    {
        decimal draw = rune.DynamicVars.Cards.BaseValue;
        if (draw != decimal.Truncate(draw) || draw is < 0 or > int.MaxValue)
            throw Unsupported("Giant Slayer uses an unsupported hand draw amount");
        return new(rune.Id.Entry, (int)draw, rune.DynamicVars["EnemyMaxHpPerPercent"].IntValue,
            rune.DynamicVars["DamagePerStepPercent"].BaseValue, rune.DynamicVars["MaxBonusPercent"].BaseValue);
    }

    private static void ApplyGiantSlayerDraw(HotRules rules, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.ActorSlot == 0 && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PlayerGiantSlayer is { } slayer
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == slayer.Entry)
            args.HandDrawCount = checked(args.HandDrawCount + slayer.Draw);
    }

    private static void ApplyEnemyHitPowers(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, in HotHookArgs args, PowerEffects powers)
    {
        if (args.ActorSlot < 3 || args.TargetSlot >= 3 || args.UnblockedDamage <= 0
            || !HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            || !HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            || HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp <= 0)
            return;

        if (powers.EnemyOminousPact)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, args.ActorSlot,
                powers.EnemyDoomDefId, Math.Min(args.UnblockedDamage, 999999999), isCardSource: args.CardDefId != 0);
        if (powers.EnemyShrinkRay)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, args.ActorSlot,
                powers.EnemyShrinkDefId, 1, isCardSource: args.CardDefId != 0);
        if (powers.EnemyFirebrand && !_resolvingBurn && !scratch.NeedsChoice)
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, args.ActorSlot,
                powers.BurnDefId, 2, isCardSource: args.CardDefId != 0);
        if (powers.EnemyCorrosion && args.TargetSlot == 0 && !scratch.NeedsChoice)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, args.ActorSlot,
                HotPowerId.FrailPower, 1, isCardSource: args.CardDefId != 0);
    }
}
