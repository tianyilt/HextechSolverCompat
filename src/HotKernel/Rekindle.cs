using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record RekindleEffect(string Entry, int Cards, int Energy);

    private static RekindleEffect CaptureRekindle(RekindleRune rune)
    {
        int cards = rune.DynamicVars.Cards.IntValue;
        decimal energy = rune.DynamicVars.Energy.BaseValue;
        if (cards <= 0 || energy != decimal.Truncate(energy) || energy is < 0 or > int.MaxValue)
            throw Unsupported("Rekindle uses an unsupported exhaust threshold or Energy amount");

        return new(rune.Id.Entry, cards, (int)energy);
    }

    private static void DefineRekindle(HotRootBuilder.BuilderContext ctx, RekindleEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Rekindle definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterCardExhausted, true);
    }

    private static void ApplyRekindle(ref CombatHotState s, HotRules rules, HotExecScratch scratch,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.Rekindle is not { } rekindle)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != rekindle.Entry)
            return;

        ref int count = ref s.RelicStates[relic.StateSlot].Current;
        long exhausted = (long)count + 1;
        count = (int)(exhausted % rekindle.Cards);
        int energy = checked((int)(exhausted / rekindle.Cards * rekindle.Energy));
        if (energy > 0)
            HotCombatEngine.GainEnergy(ref s, rules, energy);
    }
}
