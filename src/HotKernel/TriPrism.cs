using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record TriPrismEffect(string Entry, HashSet<string> EligibleCards, byte[]? Slots = null);

    private static readonly FieldInfo TriPrismTriggered = AccessTools.DeclaredField(typeof(TriPrismRune), "_triggeredThisTurn");
    private static readonly FieldInfo TriPrismTurn = AccessTools.DeclaredField(typeof(HextechRelicBase), "_turnScopedTurnNumber");
    private static readonly FieldInfo TriPrismCombat = AccessTools.DeclaredField(typeof(HextechRelicBase), "_turnScopedCombatState");

    private static TriPrismEffect? CaptureTriPrism(Player owner)
    {
        var rune = owner.Relics.OfType<TriPrismRune>().FirstOrDefault(relic => !relic.IsMelted);
        return rune == null ? null : new(rune.Id.Entry, ModelDb.AllCards
            .Where(HextechColorlessCardHelper.IsColorlessCard).Select(card => card.Id.Entry).ToHashSet(StringComparer.Ordinal));
    }

    private static HotRelicState CaptureTriPrismState(TriPrismRune rune)
    {
        int turn = rune.Owner.PlayerCombatState?.TurnNumber ?? -1;
        bool used = rune.Owner.Creature.CombatState is { } combat
            && ReferenceEquals(TriPrismCombat.GetValue(rune), combat)
            && Equals(TriPrismTurn.GetValue(rune), turn)
            && TriPrismTriggered.GetValue(rune) is true;
        return new HotRelicState { Current = used ? 1 : 0 };
    }

    private static TriPrismEffect DefineTriPrism(HotRootBuilder.BuilderContext ctx,
        List<HotActiveRelic> activeRelics, TriPrismEffect prism)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == prism.Entry);
        if (index < 0)
            throw Unsupported("Tri-Prism definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, prism.Entry, HotHookMask.ModifyCardPlayCount, true);
        return prism with { Slots = activeRelics.Where(relic => relic.RelicDefId == index).Select(relic => relic.StateSlot).ToArray() };
    }

    private static bool HasAvailableTriPrism(in CombatHotState s, HotRules rules, ushort cardDefId, TriPrismEffect? prism)
    {
        if (prism?.Slots is not { } slots || !prism.EligibleCards.Contains(rules.Cards[cardDefId].Entry))
            return false;
        foreach (byte slot in slots)
            if (s.RelicStates[slot].Current == 0)
                return true;
        return false;
    }

    private static void ApplyTriPrismReplay(ref CombatHotState s, HotRules rules, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.ActorSlot != 0 || args.CardDefId == 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.TriPrism is not { } prism)
            return;
        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (rules.Relics[relic.RelicDefId].Entry != prism.Entry || relic.StateSlot >= s.RelicStateCount
            || s.RelicStates[relic.StateSlot].Current != 0
            || !prism.EligibleCards.Contains(rules.Cards[args.CardDefId].Entry))
            return;
        args.PlayCount++;
        s.RelicStates[relic.StateSlot].Current = 1;
    }
}
