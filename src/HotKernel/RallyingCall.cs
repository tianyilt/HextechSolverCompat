using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static bool _playingRallyingCallMatches;

    private static void ApplyRallyingCall(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || _playingRallyingCallMatches || args.ActorSlot != 0
            || args.CardDefId == 0 || scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s)
            || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.RallyingCallEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        string model = rules.Cards[args.CardDefId].Entry;
        Span<ushort> matches = stackalloc ushort[HotLimits.MaxCards];
        int count = 0;
        int drawEnd = s.DrawStart + s.DrawCount;
        for (int i = s.DrawStart; i < drawEnd; i++)
        {
            if (s.Cards[i].CardUid != args.CardUid && rules.Cards[s.Cards[i].CardDefId].Entry == model)
                matches[count++] = HotCombatEngine.EnsureCardUid(ref s, i);
        }

        if (count == 0)
            return;

        _playingRallyingCallMatches = true;
        try
        {
            foreach (ushort uid in matches[..count])
            {
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s) || s.Player.CurrentHp <= 0)
                    break;

                int cardIndex = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, uid);
                if (cardIndex < 0)
                    continue;

                ref readonly HotCard card = ref s.Cards[cardIndex];
                int target = -1;
                if (HotCombatEngine.GetEffectiveCardTargetType(in s, in card, rules.Cards[card.CardDefId], rules)
                    == TargetType.AnyEnemy)
                {
                    target = args.TargetSlot - 3;
                    if (!HotCombatEngine.IsValidEnemyTarget(in s, target))
                        target = FirstRallyingCallTarget(in s);
                    if (target < 0)
                        break;
                }

                HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, cardIndex, target);
            }
        }
        finally
        {
            _playingRallyingCallMatches = false;
        }
    }

    private static int FirstRallyingCallTarget(in CombatHotState s)
    {
        int target = -1;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (HotCombatEngine.IsValidEnemyTarget(in s, slot)
                && (target < 0 || s.Enemies[slot].Vital.CombatId < s.Enemies[target].Vital.CombatId))
                target = slot;
        }
        return target;
    }
}
