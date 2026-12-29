using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Orbs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const int VoltaicHistorySlots = 12;
    private const int OrbsPerHistoryWord = 10;

    private static HotOrbId[] CaptureVoltaicHistory(Player owner)
        => CombatManager.Instance.History.Entries.OfType<OrbChanneledEntry>()
            .Where(entry => entry.Actor.Player == owner)
            .Select(entry => entry.Orb switch
            {
                LightningOrb => HotOrbId.Lightning,
                FrostOrb => HotOrbId.Frost,
                DarkOrb => HotOrbId.Dark,
                PlasmaOrb => HotOrbId.Plasma,
                GlassOrb => HotOrbId.Glass,
                _ => HotOrbId.None,
            }).Where(orb => orb != HotOrbId.None).ToArray();

    private static int AddVoltaicHistory(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, HotOrbId[] history)
    {
        int start = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
            "HEXTECH_COMPAT_VOLTAIC_HISTORY", HotHookMask.AfterOrbChanneled, 0);
        for (int i = 0; i < VoltaicHistorySlots; i++)
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                $"HEXTECH_COMPAT_VOLTAIC_ORBS_{i}", HotHookMask.None, 0);
        foreach (HotOrbId orb in history)
            RecordVoltaicOrb(ref hot, start, orb);
        return start;
    }

    private static void RecordVoltaicOrb(ref CombatHotState s, int slot, HotOrbId orb)
    {
        if (orb is < HotOrbId.Lightning or > HotOrbId.Glass)
            return;
        int index = s.RelicStates[slot].Current;
        if (index >= VoltaicHistorySlots * OrbsPerHistoryWord * 2)
            throw new HotCapacityExceededException("Upgrade: Voltaic orb history exceeds 240 channels.");

        int word = index / OrbsPerHistoryWord;
        int encoded = (int)orb << ((index % OrbsPerHistoryWord) * 3);
        ref HotRelicState entry = ref s.RelicStates[slot + 1 + word / 2];
        if (word % 2 == 0)
            entry.Current |= encoded;
        else
            entry.PreviousOrAux |= encoded;
        s.RelicStates[slot].Current++;
    }

    private static void RecordVoltaicChannel(ref CombatHotState s, HotRules rules, HotHookMask hook,
        ref HotHookArgs args, byte phaseMask)
    {
        if (hook == HotHookMask.AfterOrbChanneled && phaseMask == 3 && args.ActorSlot == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.VoltaicSlot >= 0)
            RecordVoltaicOrb(ref s, effects.Powers.VoltaicSlot, HotCombatEngine.GetOrbId(rules, args.OrbTypeId));
    }

    private static void ReplayVoltaicHistory(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int slot)
    {
        // Each replay sees the history at the start of that play. Channels append as they resolve.
        int count = s.RelicStates[slot].Current;
        for (int i = 0; i < count && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
        {
            int word = i / OrbsPerHistoryWord;
            HotRelicState entry = s.RelicStates[slot + 1 + word / 2];
            int encoded = word % 2 == 0 ? entry.Current : entry.PreviousOrAux;
            HotOrbId orb = (HotOrbId)((encoded >> ((i % OrbsPerHistoryWord) * 3)) & 7);
            HotCombatEngine.ChannelOrb(ref s, ref cold, rules, scratch, orb);
        }
    }
}
