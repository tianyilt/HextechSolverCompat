using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record MadScientistEffect(string Entry, int Slots);

    private static MadScientistEffect? CaptureMadScientist(Player owner)
        => owner.GetRelic<MadScientistRune>() is { } rune
            ? new(rune.Id.Entry, rune.DynamicVars["OrbSlots"].IntValue)
            : null;

    private static void DefineMadScientist(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        MadScientistEffect scientist)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == scientist.Entry);
        if (index < 0)
            throw Unsupported("Mad Scientist definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, scientist.Entry, HotHookMask.AfterOrbChanneled, false);
        CaptureOrbOverflow(ctx, ref hot);
    }

    private static void ApplyMadScientist(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterOrbChanneled || args.ActorSlot != 0 || s.Player.CurrentHp <= 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.MadScientist is not { } scientist || activeRelicIdx >= rules.ActiveRelics.Length
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != scientist.Entry)
            return;

        AddOrbSlotsWithOverflow(ref s, scientist.Slots);
    }
}
