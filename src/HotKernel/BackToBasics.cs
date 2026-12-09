using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const decimal BackToBasicsMultiplier = 1.4m;

    private static void InstallBackToBasics(Harmony harmony)
    {
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ExecutePlayCard),
            prefix: nameof(CheckBackToBasicsManualPlay));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.EnumerateLegalActions),
            postfix: nameof(FilterBackToBasicsActions));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.EnumerateLegalActionsWithCosts),
            postfix: nameof(FilterBackToBasicsActions));
    }

    private static bool CheckBackToBasicsManualPlay(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        int handIdx, ref bool __result)
    {
        if ((uint)handIdx >= s.HandCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (!ReachedEnemyBasicsLimit(in s, effects.Powers)
                && (!effects.Powers.BackToBasics || HasBackToBasicsLegalCost(in s, cold, rules, handIdx))))
            return true;

        __result = false;
        return false;
    }

    private static void FilterBackToBasicsActions(in CombatHotState s, HotColdSidecar? cold, HotRules rules,
        Span<HotAction> dst, ref int __result)
    {
        if (__result == 0 || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (!effects.Powers.BackToBasics && effects.Powers.EnemyBasicsSlot < 0))
            return;

        bool limitReached = ReachedEnemyBasicsLimit(in s, effects.Powers);

        // Several targets can share the same card and effective cost.
        Span<sbyte> legality = stackalloc sbyte[HotLimits.MaxCards];
        legality.Clear();
        int retained = 0;
        for (int i = 0; i < __result; i++)
        {
            HotAction action = dst[i];
            if (action.Kind == HotActionKind.PlayCard)
            {
                if (limitReached)
                    continue;
                if (!effects.Powers.BackToBasics)
                {
                    dst[retained++] = action;
                    continue;
                }
                int card = action.SlotOrHandIdx;
                if (legality[card] == 0)
                    legality[card] = HasBackToBasicsLegalCost(in s, cold, rules, card) ? (sbyte)1 : (sbyte)-1;
                if (legality[card] < 0)
                    continue;
            }
            dst[retained++] = action;
        }
        __result = retained;
    }

    private static bool ReachedEnemyBasicsLimit(in CombatHotState s, PowerEffects powers)
        => powers.EnemyBasicsSlot >= 0 && s.RelicStates[powers.EnemyBasicsSlot].Current >= powers.EnemyBasicsLimit;

    private static bool HasBackToBasicsLegalCost(in CombatHotState s, HotColdSidecar? cold, HotRules rules, int handIdx)
    {
        ref readonly HotCard card = ref s.Cards[handIdx];
        return (card.Flags & HotCardFlags.CostsX) != 0
            || HotCombatEngine.GetEffectiveEnergyCost(in s, in card, cold, rules, isInPlayablePile: true) < 3;
    }
}
