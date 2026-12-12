using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record OrbSymbiosisEffect(string Entry, int Copies);

    [ThreadStatic]
    private static HashSet<byte>? _duplicatingOrbs;

    private static void ApplyOrbSymbiosis(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || args.OrbTypeId == 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.OrbSymbiosis is not { Copies: > 0 } symbiosis
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != symbiosis.Entry
            || !(_duplicatingOrbs ??= []).Add(activeRelicIdx))
            return;

        byte orbType = args.OrbTypeId;
        try
        {
            for (int i = 0; i < symbiosis.Copies && !scratch.NeedsChoice
                && !HotCombatEngine.IsOverOrEnding(in s); i++)
                HotCombatEngine.ChannelOrb(ref s, ref cold, rules, scratch, orbType);
        }
        finally
        {
            _duplicatingOrbs.Remove(activeRelicIdx);
        }
    }
}
