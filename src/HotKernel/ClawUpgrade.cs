using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyClawUpgrade(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || args.ActorSlot != 0 || args.CardDefId == 0
            || rules.Cards[args.CardDefId].CardId != HotCustomCardId.Claw
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ClawUpgradeEntry is not { } entry
            || activeRelicIdx >= rules.ActiveRelics.Length
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        for (int i = 0; i < s.TotalCardCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            if (rules.Cards[card.CardDefId].CardId == HotCustomCardId.Claw)
                card.Var0Delta++;
        }
    }
}
