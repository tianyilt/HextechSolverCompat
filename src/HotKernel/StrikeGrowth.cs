using System.Reflection.Emit;
using CombatSolver;
using CombatSolver.HotKernel;
using CombatSolver.HotSearch;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record StrikeGrowthEffect(string Entry, int FirstSlot);
    private static GrowthSourceHandle _strikeGrowth;

    private static void InstallStrikeGrowth()
    {
        _strikeGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.StrikeUpgrade",
            () => ModelDb.Card<StrikeIronclad>(),
            card => !card.IsCanonical && StrikeUpgradeRune.IsBasicStrike(card)
                && card.Owner?.GetRelic<StrikeUpgradeRune>() is { IsMelted: false },
            _ => "Upgrade: Strike");
    }

    private static void DefineStrikeGrowth(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        if (_capture is not { } capture || capture.State.Players[0] is not { } owner
            || owner.GetRelic<StrikeUpgradeRune>() is not { IsMelted: false } rune
            || owner.PlayerCombatState is not { } combat)
            return;

        var played = CombatManager.Instance.History.Entries.OfType<CardPlayFinishedEntry>()
            .Where(entry => entry.CardPlay.Card.Owner == owner && StrikeUpgradeRune.IsBasicStrike(entry.CardPlay.Card))
            .Select(entry => entry.CardPlay.Card.DeckVersion ?? entry.CardPlay.Card)
            .ToHashSet<CardModel>(ReferenceEqualityComparer.Instance);
        // Use permanent deck order so each bit means the same thing at every turn boundary.
        var indices = new Dictionary<CardModel, int>(ReferenceEqualityComparer.Instance);
        foreach (CardModel deckCard in owner.Deck.Cards)
        {
            if (StrikeUpgradeRune.IsBasicStrike(deckCard) && deckCard.IsUpgradable)
                indices.Add(deckCard, indices.Count);
        }
        if (indices.Count == 0)
            return;

        int firstSlot = hot.RelicStateCount;
        for (int i = 0; i < (indices.Count + 31) / 32; i++)
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, $"HEXTECH_COMPAT_STRIKE_{i}", HotHookMask.None, 0);

        // Historical plays set the deduplication bits, but earn no credit on the new route.
        foreach (CardModel deckCard in played)
        {
            if (indices.TryGetValue(deckCard, out int deckIndex))
                hot.RelicStates[firstSlot + deckIndex / 32].Current |= 1 << (deckIndex % 32);
        }

        int index = 0;
        foreach (CardModel card in combat.AllCards)
        {
            ref HotCard hotCard = ref hot.Cards[index++];
            HotCardDef def = ctx.Cards[hotCard.CardDefId];
            // The packer can renumber CardUid between actions. Basic Strikes have no stock private state.
            if (def.PrivateKind == HotCardPrivateKind.None && StrikeUpgradeRune.IsBasicStrike(card)
                && indices.TryGetValue(card.DeckVersion ?? card, out int deckIndex))
                hotCard.CardPrivate = deckIndex + 1;
        }

        int relicIndex = ctx.Relics.FindIndex(def => def.Entry == rune.Id.Entry);
        if (relicIndex < 0)
            throw Unsupported("Upgrade: Strike definition could not be captured");
        ctx.Relics[relicIndex] = CreateBridgeRelic((ushort)relicIndex, rune.Id.Entry, HotHookMask.AfterCardPlayed, false);
        _capture = capture with { Effects = capture.Effects with { Powers = capture.Effects.Powers with
            { StrikeGrowth = new(rune.Id.Entry, firstSlot) } } };
    }

    private static int GetStrikeGrowth(in CombatHotState s) => s.PadCore1 | (s.PadCore2 << 8);

    private static void TrackStrikeGrowth(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || args.ActorSlot != 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.StrikeGrowth is not { } strike
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != strike.Entry
            || (uint)args.CardIdx >= s.TotalCardCount)
            return;

        ref readonly HotCard card = ref s.Cards[args.CardIdx];
        HotCardDef def = rules.Cards[card.CardDefId];
        if (card.CardPrivate <= 0 || (card.Flags & HotCardFlags.HasDeckVersion) == 0
            || def.PrivateKind != HotCardPrivateKind.None || !IsUpgradeableBasicStrike(def))
            return;

        int deckIndex = card.CardPrivate - 1;
        ref int played = ref s.RelicStates[strike.FirstSlot + deckIndex / 32].Current;
        int bit = 1 << (deckIndex % 32);
        if ((played & bit) != 0)
            return;

        played |= bit;
        int count = GetStrikeGrowth(in s) + 1;
        s.PadCore1 = unchecked((byte)count);
        s.PadCore2 = (byte)(count >> 8);
    }

    private static IEnumerable<CodeInstruction> MaterializeStrikeGrowth(IEnumerable<CodeInstruction> instructions)
    {
        var code = ReplaceReadonlySpanIndexers(instructions).ToList();
        var extract = AccessTools.DeclaredMethod(typeof(HotEvaluator), nameof(HotEvaluator.ExtractStage1));
        var setter = AccessTools.PropertySetter(typeof(SolverSnapshot), nameof(SolverSnapshot.GrowthRewards));
        int summary = code.FindLastIndex(instruction => instruction.Calls(extract));
        int assign = code.FindIndex(instruction => instruction.Calls(setter));
        if (summary < 6 || assign <= summary || (code[summary - 6].opcode != OpCodes.Ldloca && code[summary - 6].opcode != OpCodes.Ldloca_S))
            throw new InvalidOperationException("Could not locate the final route state for Strike Growth.");

        var state = new CodeInstruction(code[summary - 6].opcode, code[summary - 6].operand);
        var policy = new CodeInstruction(code[summary - 5].opcode, code[summary - 5].operand);
        state.labels.AddRange(code[assign].labels);
        code[assign].labels.Clear();
        code.InsertRange(assign, [state, policy,
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReportStrikeGrowth)))]);
        return code;
    }

    private static GrowthValues ReportStrikeGrowth(GrowthValues rewards, in CombatHotState state, in HotSearchPolicy policy)
    {
        int count = GetStrikeGrowth(in state);
        if (policy.IgnoreLongTermRewards)
            return rewards;
        if (count > 0)
            rewards = rewards.With(_strikeGrowth, count);
        if ((state.PadCore3 & SacredTreasuresGrowthBit) != 0)
            rewards = rewards.With(_sacredTreasuresGrowth, 1);
        if ((state.PadCore3 & WitchcapGrowthBit) != 0)
            rewards = rewards.With(_witchcapGrowth, 1);
        if ((state.PadCore3 & IcathiasFallGrowthBit) != 0)
            rewards = rewards.With(_icathiasFallGrowth, 1);
        if (state.Fool.Pad1 > 0)
            rewards = rewards.With(_solidTimeGrowth, state.Fool.Pad1);
        return rewards;
    }
}
