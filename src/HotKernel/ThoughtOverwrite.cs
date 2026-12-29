using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record ThoughtOverwriteEffect(string Entry, int Replays);

    private static void DefineThoughtOverwrite(HotRootBuilder.BuilderContext ctx, ThoughtOverwriteEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Thought Overwrite definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.ModifyCardPlayCount, false);
    }

    private static void ApplyThoughtOverwrite(in CombatHotState s, HotRules rules, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.ActorSlot != 0 || (uint)args.CardIdx >= s.TotalCardCount || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ThoughtOverwrite is not { } overwrite
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != overwrite.Entry)
            return;

        if (HotCombatEngine.IsCardEthereal(in s, in s.Cards[args.CardIdx], rules))
            args.PlayCount += overwrite.Replays;
    }
}
