using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record HappyAccidentEffect(string Entry, int OrbsPerStatus, string PlayerKey, string[] HashPrefix);

    private static readonly FieldInfo HappyAccidentOrdinal =
        AccessTools.DeclaredField(typeof(HappyAccidentRune), "_localStatusOrbOrdinal");

    private static HappyAccidentEffect CaptureHappyAccident(Player owner, HappyAccidentRune rune)
    {
        var run = (RunState)owner.RunState;
        return new(rune.Id.Entry, rune.DynamicVars["OrbCount"].IntValue, HextechStableRandom.PlayerKey(owner),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]);
    }

    private static void ApplyHappyAccident(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.HappyAccident is not { OrbsPerStatus: > 0 } accident)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != accident.Entry)
            return;

        int statusCount = 0;
        for (int i = 0; i < s.TotalCardCount; i++)
            if (rules.Cards[s.Cards[i].CardDefId].Type == CardType.Status)
                statusCount++;

        int orbCount = HappyAccidentRune.ResolveOrbCount(statusCount, accident.OrbsPerStatus);
        string round = s.RoundNumber.ToString();
        for (int i = 0; i < orbCount && !scratch.NeedsChoice; i++)
        {
            int ordinal = s.RelicStates[relic.StateSlot].Current++;
            int roll = HextechStableRandom.IndexFromRawParts(5,
                [.. accident.HashPrefix, "|happy-accident-exhaust-status-orb|", accident.PlayerKey,
                    "|round|", round, "|ordinal|", ordinal.ToString()]);
            HotCombatEngine.ChannelOrb(ref s, ref cold, rules, scratch, (HotOrbId)((int)HotOrbId.Lightning + roll));
        }
    }
}
