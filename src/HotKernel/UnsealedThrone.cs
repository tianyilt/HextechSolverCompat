using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record UnsealedThroneEffect(string Entry, int Energy, int Copies);

    private static UnsealedThroneEffect CaptureUnsealedThrone(UnsealedThroneRune rune, UnsealedThroneEffect? existing)
    {
        decimal energy = rune.DynamicVars.Energy.BaseValue;
        if (energy != decimal.Truncate(energy) || energy is < 0 or > int.MaxValue)
            throw Unsupported("Unsealed Throne uses an unsupported Energy amount");
        if (existing is not null && existing.Energy != energy)
            throw Unsupported("Unsealed Throne copies have different Energy amounts");

        return new(rune.Id.Entry, (int)energy, (existing?.Copies ?? 0) + 1);
    }

    private static void DefineUnsealedThrone(HotRootBuilder.BuilderContext ctx, UnsealedThroneEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Unsealed Throne definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterStarsSpent, false);
    }

    // GainStars resolves Black Hole before the player relics in the native callback order.
    private static void ApplyUnsealedThroneOnGain(ref CombatHotState s, HotRules rules, int amount)
    {
        if (amount > 0 && s.Player.CurrentHp > 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.UnsealedThrone is { Energy: > 0 } throne)
        {
            for (int i = 0; i < throne.Copies; i++)
                HotCombatEngine.GainEnergy(ref s, rules, throne.Energy);
        }
    }

    private static void ApplyUnsealedThroneOnSpend(ref CombatHotState s, HotRules rules,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot == 0 && args.StarsSpent > 0 && s.Player.CurrentHp > 0
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.UnsealedThrone is { Energy: > 0 } throne
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == throne.Entry)
            HotCombatEngine.GainEnergy(ref s, rules, throne.Energy);
    }
}
