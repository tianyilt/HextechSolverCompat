using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record UnbrokenSongEffect(string Entry, int Stretch);

    private static HotRelicState CaptureUnbrokenSong(UnbrokenSongRune rune)
    {
        var combat = AccessTools.DeclaredField(typeof(HextechRelicBase), "_turnScopedCombatState").GetValue(rune);
        int turn = (int)AccessTools.DeclaredField(typeof(HextechRelicBase), "_turnScopedTurnNumber").GetValue(rune)!;
        if (rune.Owner.Creature.CombatState is not { } current || !ReferenceEquals(combat, current)
            || rune.Owner.PlayerCombatState?.TurnNumber != turn)
            return default;

        int rewarded = (int)AccessTools.DeclaredField(typeof(UnbrokenSongRune), "_rewardedMelodiesThisTurn").GetValue(rune)!;
        return new HotRelicState { Current = rewarded, PreviousOrAux = turn };
    }

    private static void ApplyUnbrokenSong(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.AfterCardPlayed or HotHookMask.AfterSideTurnStart)
            || args.ActorSlot != 0 || s.CurrentSide != HotCombatSide.Player || s.Player.CurrentHp <= 0
            || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.UnbrokenSong is not { } song)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != song.Entry)
            return;

        ref HotRelicState state = ref s.RelicStates[relic.StateSlot];
        if (state.PreviousOrAux != s.PlayerTurnNumber)
            state = new HotRelicState { PreviousOrAux = s.PlayerTurnNumber };

        int melodies = 0;
        for (int i = 0; i < 3; i++)
            if (s.Fool.MelodyStarted[i] > 0)
                melodies++;

        if (melodies <= state.Current || song.Stretch <= 0)
            return;
        int stretch = (melodies - state.Current) * song.Stretch;
        state.Current = melodies;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0, HotPowerId.StretchPower, stretch);
    }
}
