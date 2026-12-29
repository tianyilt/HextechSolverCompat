using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record PactsEndUpgradeEffect(string Entry, decimal DamagePerExhaust);

    private static void ApplyPactsEndDamageBonus(in CombatHotState s, HotRules rules, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.TargetSlot < 3 || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].CardId != HotCustomCardId.PactsEnd
            || activeRelicIdx >= rules.ActiveRelics.Length
            || (args.ActorSlot < 3 && !HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot))
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PactsEndUpgrade is not { } upgrade
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != upgrade.Entry)
            return;

        args.DecimalValue += PactsEndUpgradeRune.CalculateBonusDamage(s.ExhaustCount, upgrade.DamagePerExhaust);
    }
}
