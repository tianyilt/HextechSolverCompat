using System.Numerics;
using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record OvertoneEffect(string Entry, int Energy);

    private static readonly AccessTools.FieldRef<OvertoneRune, int> OvertoneRewardedMask =
        AccessTools.FieldRefAccess<OvertoneRune, int>("_rewardedMelodyMaskThisTurn");
    private static readonly FieldInfo OvertoneTrackedCombat =
        AccessTools.Field(typeof(HextechRelicBase), "_turnScopedCombatState");
    private static readonly AccessTools.FieldRef<HextechRelicBase, int> OvertoneTrackedTurn =
        AccessTools.FieldRefAccess<HextechRelicBase, int>("_turnScopedTurnNumber");

    private static OvertoneEffect? CaptureOvertone(Player player)
        => HextechPlayerContextHelper.IsFoolPlayer(player)
            && player.GetRelic<OvertoneRune>() is { IsMelted: false } rune
            ? new(rune.Id.Entry, rune.DynamicVars.Energy.IntValue)
            : null;

    private static HotRelicState CaptureOvertoneState(OvertoneRune rune)
        => new()
        {
            Current = ReferenceEquals(OvertoneTrackedCombat.GetValue(rune), rune.Owner.Creature.CombatState)
                && OvertoneTrackedTurn(rune) == rune.Owner.PlayerCombatState?.TurnNumber
                ? OvertoneRewardedMask(rune)
                : 0,
        };

    private static void DefineOvertone(HotRootBuilder.BuilderContext ctx, OvertoneEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Overtone definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry,
            HotHookMask.BeforeSideTurnStart | HotHookMask.AfterPlayerTurnStartEarly | HotHookMask.AfterCardPlayed, true);
    }

    private static void ApplyOvertone(ref CombatHotState s, HotRules rules, HotHookMask hook,
        byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.BeforeSideTurnStart or HotHookMask.AfterPlayerTurnStartEarly or HotHookMask.AfterCardPlayed)
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.Overtone is not { } effect)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != effect.Entry)
            return;

        ref int rewarded = ref s.RelicStates[relic.StateSlot].Current;
        if (hook == HotHookMask.BeforeSideTurnStart)
        {
            if (args.Side == HotCombatSide.Player)
                rewarded = 0;
            return;
        }

        if (args.ActorSlot != 0 || s.CurrentSide != HotCombatSide.Player || s.Player.CurrentHp <= 0)
            return;

        int held = 0;
        for (int melody = 0; melody < 3; melody++)
            if (HotFoolTarot.PlayedMelody(in s, melody))
                held |= 1 << melody;

        int gained = held & ~rewarded;
        if (gained == 0)
            return;

        rewarded |= gained;
        HotCombatEngine.GainEnergy(ref s, rules, checked(effect.Energy * BitOperations.PopCount((uint)gained)));
    }
}
