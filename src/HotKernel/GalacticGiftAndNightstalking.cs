using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record GalacticGiftEffect(string Entry, int Threshold, int Reward, int Spent, int Slot = -1);

    private static void ApplyGalacticGift(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterStarsSpent || args.ActorSlot != 0 || args.StarsSpent <= 0
            || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.GalacticGift is not { Slot: >= 0 } gift
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != gift.Entry)
            return;

        ref int spent = ref s.RelicStates[gift.Slot].Current;
        int totalSpent = checked(spent + args.StarsSpent);
        spent = totalSpent % gift.Threshold;
        int reward = checked(totalSpent / gift.Threshold * gift.Reward);
        if (reward > 0)
            HotCombatEngine.GainStars(ref s, ref cold, rules, scratch, reward);
    }

    private static void ApplyNightstalking(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int slot)
    {
        ref int draws = ref s.RelicStates[slot].Current;
        if (++draws < NightstalkingEnemyHex.CardsPerSlippery)
            return;

        draws = 0;
        for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
        {
            byte enemy = s.ActiveEnemyRoster[i];
            if ((s.Enemies[enemy].Vital.Flags & HotCreatureFlags.Alive) == 0)
                continue;

            byte target = (byte)(3 + enemy);
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target,
                HotPowerId.SlipperyPower, 1);
        }
    }
}
