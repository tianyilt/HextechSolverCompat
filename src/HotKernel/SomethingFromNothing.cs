using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record SomethingFromNothingEffect(string Entry, int Cards);

    private static void DefineSomethingFromNothing(HotRootBuilder.BuilderContext ctx, SomethingFromNothingEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Something From Nothing definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterCardPlayed, false);
    }

    private static void ApplySomethingFromNothing(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (scratch.NeedsChoice || args.ActorSlot != 0 || (uint)args.CardIdx >= s.TotalCardCount
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.SomethingFromNothing is not { } something
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != something.Entry
            || !HotCombatEngine.IsCardEthereal(in s, in s.Cards[args.CardIdx], rules))
            return;

        HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, something.Cards, fromHandDraw: false);
    }
}
