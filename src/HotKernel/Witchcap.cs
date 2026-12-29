using CombatSolver;
using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record WitchcapEffect(string Entry, int CardsNeeded, int Energy, int Draw);
    private const byte WitchcapGrowthBit = 1 << 1;
    private static GrowthSourceHandle _witchcapGrowth;

    private static void RegisterWitchcapGrowth()
    {
        _witchcapGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.WoogletsWitchcap",
            () => ModelDb.Card<Apotheosis>(),
            card => !card.IsCanonical && card.Owner?.GetRelic<WoogletsWitchcapQuestRune>()
                is { IsMelted: false, SavedQuestCompleted: false },
            _ => "Wooglet's Witchcap",
            _ => GrowthOpportunityTarget.Bounded(1));
    }

    private static WitchcapEffect? CaptureWitchcap(WoogletsWitchcapQuestRune? rune)
        => rune is { IsMelted: false }
            ? new(rune.Id.Entry, rune.DynamicVars["CardsNeeded"].IntValue,
                rune.DynamicVars.Energy.IntValue, rune.DynamicVars.Cards.IntValue)
            : null;

    private static HotRelicState CaptureWitchcapState(WoogletsWitchcapQuestRune rune)
        => new() { Current = rune.SavedQuestCompleted ? 0 : rune.DisplayAmount,
            PreviousOrAux = rune.SavedQuestCompleted ? 1 : 0 };

    private static void DefineWitchcap(HotRootBuilder.BuilderContext ctx, WitchcapEffect quest)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == quest.Entry);
        if (index < 0)
            throw Unsupported("Wooglet's Witchcap definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, quest.Entry,
            HotHookMask.BeforeSideTurnStart | HotHookMask.AfterCardPlayed
            | HotHookMask.ModifyMaxEnergy | HotHookMask.ModifyHandDraw, true);
    }

    private static void ApplyWitchcap(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.AfterCardPlayed
                or HotHookMask.ModifyMaxEnergy or HotHookMask.ModifyHandDraw)
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.Witchcap is not { } quest)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != quest.Entry)
            return;

        ref HotRelicState state = ref s.RelicStates[relic.StateSlot];
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side == HotCombatSide.Player)
                state.Current = 0;
            return;
        }
        if (args.ActorSlot != 0)
            return;

        if (state.PreviousOrAux != 0)
        {
            if (hook == HotHookMask.ModifyMaxEnergy)
                args.MaxEnergy = checked(args.MaxEnergy + quest.Energy);
            if (hook == HotHookMask.ModifyHandDraw)
                args.HandDrawCount = checked(args.HandDrawCount + quest.Draw);
            return;
        }
        if (hook == HotHookMask.AfterCardPlayed && args.CardDefId != 0 && ++state.Current >= quest.CardsNeeded)
        {
            state.Current = 0;
            state.PreviousOrAux = 1;
            s.PadCore3 |= WitchcapGrowthBit;
        }
    }
}
