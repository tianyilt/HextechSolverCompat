using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record ScaredStiffEffect(string Entry, string PlayerKey, string[] HashPrefix);
    private sealed record LifeFlowEffect(string Entry, decimal HealFraction);

    private static readonly FieldInfo ScaredStiffOrdinal =
        AccessTools.DeclaredField(typeof(ScaredStiffRune), "_autoPlayTargetsThisCombat");

    [ThreadStatic] private static HashSet<byte>? _playingScaredStiff;

    private static void ApplyScaredStiff(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ScaredStiff is not { } scared)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != scared.Entry
            || !(_playingScaredStiff ??= []).Add(activeRelicIdx))
            return;

        try
        {
            Span<ushort> attacks = stackalloc ushort[HotLimits.MaxCards];
            int count = 0;
            for (int i = 0; i < s.HandCount; i++)
                if (rules.Cards[s.Cards[i].CardDefId].Type == CardType.Attack)
                    attacks[count++] = HotCombatEngine.EnsureCardUid(ref s, i);

            for (int i = 0; i < count && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
            {
                int cardIndex = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Hand, attacks[i]);
                if (cardIndex < 0)
                    continue;

                s.Cards[cardIndex].Flags |= HotCardFlags.ExhaustOnNextPlay;
                int ordinal = s.RelicStates[relic.StateSlot].Current++;
                int target = PickScaredStiffTarget(in s, scared, i, ordinal);
                HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, cardIndex, target);
            }
        }
        finally
        {
            _playingScaredStiff.Remove(activeRelicIdx);
        }
    }

    private static int PickScaredStiffTarget(in CombatHotState s, ScaredStiffEffect effect, int attackIndex, int ordinal)
    {
        Span<(uint Id, byte Slot)> targets = stackalloc (uint, byte)[HotLimits.MaxEnemies];
        int count = 0;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            if (HotCombatEngine.IsValidEnemyTarget(in s, slot))
                targets[count++] = (s.Enemies[slot].Vital.CombatId, slot);
        }

        if (count == 0)
            return -1;

        targets[..count].Sort();
        int selected = HextechStableRandom.IndexFromRawParts(count,
            [.. effect.HashPrefix, "|scared-stiff|", effect.PlayerKey, "|", s.RoundNumber.ToString(),
                "|", attackIndex.ToString(), "|", ordinal.ToString()]);
        return targets[selected].Slot;
    }

    private static void ApplyLifeFlow(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || scratch.NeedsChoice || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.LifeFlow is not { } flow
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != flow.Entry)
            return;

        int heal = Math.Max(1, (int)decimal.Floor(s.Player.MaxHp * flow.HealFraction));
        HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, 0, heal);
    }
}
