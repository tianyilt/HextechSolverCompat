using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record DevilsDanceEffect(string Entry, int AttacksPerReward, int MaxHp);

    private static DevilsDanceEffect? CaptureDevilsDance(DevilsDanceRune? rune)
    {
        if (rune is not { IsMelted: false })
            return null;

        int attacks = rune.DynamicVars["AttacksPerMaxHp"].IntValue;
        if (attacks <= 0)
            throw Unsupported("Devil's Dance requires a positive attack threshold");
        return new(rune.Id.Entry, attacks, rune.DynamicVars.MaxHp.IntValue);
    }

    private static void DefineDevilsDance(HotRootBuilder.BuilderContext ctx, DevilsDanceEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Devil's Dance definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterCardPlayed, true);
    }

    private static void ApplyDevilsDanceAttack(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].Type != CardType.Attack || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerDevilsDance is not { } effect)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != effect.Entry)
            return;

        if (++s.RelicStates[relic.StateSlot].Current % effect.AttacksPerReward == 0)
            HotCombatEngine.GainMaxHp(ref s, ref cold, rules, scratch, 0, effect.MaxHp);
    }
}
