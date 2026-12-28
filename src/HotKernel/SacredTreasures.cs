using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record SacredTreasuresEffect(string Entry, int CardsNeeded, int Replays);
    private const byte SacredTreasuresGrowthBit = 1;
    private const int SacredTreasuresCompleted = 1 << 3;
    private const int SacredTreasuresReplayMask = 7;
    private static GrowthSourceHandle _sacredTreasuresGrowth;

    private static readonly AccessTools.FieldRef<ThreeSacredTreasuresQuestRune, int[]> TreasurePlays =
        AccessTools.FieldRefAccess<ThreeSacredTreasuresQuestRune, int[]>("_playedThisTurn");
    private static readonly AccessTools.FieldRef<ThreeSacredTreasuresQuestRune, bool[]> TreasureReplays =
        AccessTools.FieldRefAccess<ThreeSacredTreasuresQuestRune, bool[]>("_replayedThisTurn");

    private static void RegisterSacredTreasuresGrowth()
    {
        _sacredTreasuresGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.ThreeSacredTreasures",
            () => ModelDb.Card<Apotheosis>(),
            card => !card.IsCanonical && card.Owner?.GetRelic<ThreeSacredTreasuresQuestRune>()
                is { IsMelted: false, SavedQuestCompleted: false },
            _ => "Three Sacred Treasures",
            _ => GrowthOpportunityTarget.Bounded(1));
    }

    private static SacredTreasuresEffect? CaptureSacredTreasures(ThreeSacredTreasuresQuestRune? rune)
    {
        if (rune is not { IsMelted: false })
            return null;

        int needed = rune.DynamicVars["CardsNeeded"].IntValue;
        if (needed is < 1 or > byte.MaxValue)
            throw Unsupported("Three Sacred Treasures play requirement is outside the supported range");
        return new(rune.Id.Entry, needed, rune.DynamicVars["Replays"].IntValue);
    }

    private static HotRelicState CaptureSacredTreasuresState(ThreeSacredTreasuresQuestRune rune)
    {
        if (rune.SavedQuestCompleted)
        {
            int used = SacredTreasuresCompleted;
            bool[] replayed = TreasureReplays(rune);
            for (int i = 0; i < 3; i++)
                if (replayed[i])
                    used |= 1 << i;
            return new HotRelicState { PreviousOrAux = used };
        }

        int progress = 0;
        int[] played = TreasurePlays(rune);
        int needed = rune.DynamicVars["CardsNeeded"].IntValue;
        for (int i = 0; i < 3; i++)
            progress |= Math.Min(needed, played[i]) << (i * 8);
        return new HotRelicState { Current = progress };
    }

    private static void DefineSacredTreasures(HotRootBuilder.BuilderContext ctx, SacredTreasuresEffect quest)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == quest.Entry);
        if (index < 0)
            throw Unsupported("Three Sacred Treasures definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, quest.Entry,
            HotHookMask.BeforeSideTurnStart | HotHookMask.AfterCardPlayed | HotHookMask.ModifyCardPlayCount, true);
    }

    private static void ApplySacredTreasures(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.AfterCardPlayed or HotHookMask.ModifyCardPlayCount)
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.SacredTreasures is not { } quest)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != quest.Entry)
            return;

        ref HotRelicState state = ref s.RelicStates[relic.StateSlot];
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side == HotCombatSide.Player)
            {
                state.Current = 0;
                state.PreviousOrAux &= SacredTreasuresCompleted;
            }
            return;
        }
        if (args.ActorSlot != 0 || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length)
            return;

        int type = rules.Cards[args.CardDefId].Type switch
        {
            CardType.Attack => 0,
            CardType.Skill => 1,
            CardType.Power => 2,
            _ => -1,
        };
        if (type < 0)
            return;

        if ((state.PreviousOrAux & SacredTreasuresCompleted) != 0)
        {
            int replayBit = 1 << type;
            if (hook == HotHookMask.ModifyCardPlayCount && (state.PreviousOrAux & replayBit) == 0)
            {
                state.PreviousOrAux |= replayBit;
                args.PlayCount += quest.Replays;
            }
            return;
        }
        if (hook != HotHookMask.AfterCardPlayed)
            return;

        int shift = type * 8;
        if (((state.Current >> shift) & 255) < quest.CardsNeeded)
            state.Current += 1 << shift;
        if (state.Current == quest.CardsNeeded * 0x010101)
        {
            state.Current = 0;
            state.PreviousOrAux = SacredTreasuresCompleted | SacredTreasuresReplayMask;
            s.PadCore3 |= SacredTreasuresGrowthBit;
        }
    }
}
