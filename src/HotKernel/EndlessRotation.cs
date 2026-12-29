using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static readonly AccessTools.FieldRef<EndlessRotationRune, HashSet<CardModel>?> RotationFreeCards =
        AccessTools.FieldRefAccess<EndlessRotationRune, HashSet<CardModel>?>("_freeCards");

    private static void InstallPlayerEndlessRotation(Harmony harmony)
    {
        Patch(harmony, typeof(HotRootBuilder), "BuildCard", postfix: nameof(ImportRotationWaiver));
        Patch(harmony, typeof(HotContinuationStamp), nameof(HotContinuationStamp.FormatChoiceCardKey),
            postfix: nameof(FormatRotationChoiceCardKey));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.GetEffectiveStarCost),
            postfix: nameof(ApplyRotationStarWaiver));
    }

    private static void DefinePlayerEndlessRotation(HotRootBuilder.BuilderContext ctx, string entry)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == entry);
        if (index < 0)
            throw Unsupported("Endless Rotation definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry, HotHookMask.AfterShuffle, false);
    }

    private static void ApplyPlayerEndlessRotation(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, byte activeRelicIdx)
    {
        if (s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerEndlessRotationEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        for (int i = 0; i < s.HandCount; i++)
        {
            HotCombatEngine.EnsureCardUid(ref s, i);
            ref HotCard card = ref s.Cards[i];
            HotCombatEngine.CostSetThisTurn(ref card, ref cold, 0);
            HotCostModifiers.AddTempStarCost(ref card, ref cold, 0,
                clearsWhenTurnEnds: true, clearsWhenCardIsPlayed: true);
            AddRotationWaiver(ref card, ref cold);
        }
    }

    private static void ImportRotationWaiver(CardModel card, ref HotColdSidecar? rootCold, ref HotCard __result)
    {
        if (_capture?.Effects.Powers.PlayerEndlessRotationEntry != null
            && card.Owner?.GetRelic<EndlessRotationRune>() is { IsMelted: false } rune
            && RotationFreeCards(rune)?.Contains(card) == true)
            AddRotationWaiver(ref __result, ref rootCold);
    }

    private static void AddRotationWaiver(ref HotCard card, ref HotColdSidecar? cold)
    {
        if (card.BaseStarCost > 0 && !HasRotationWaiver(in card, cold))
            HotCostModifiers.AddTempStarCost(ref card, ref cold, 0,
                clearsWhenTurnEnds: true, clearsWhenCardIsPlayed: false);
    }

    private static bool HasRotationWaiver(in HotCard card, HotColdSidecar? cold)
    {
        int count = HotCostModifiers.GetTempStarCostCount(in card, cold);
        for (int i = 0; i < count; i++)
        {
            HotTempStarCost cost = HotCostModifiers.GetTempStarCostAt(in card, cold, i);
            if (IsRotationWaiver(cost))
                return true;
        }
        return false;
    }

    private static bool IsRotationWaiver(HotTempStarCost cost)
        => cost.Cost == 0 && cost.ClearsWhenTurnEnds && !cost.ClearsWhenCardIsPlayed;

    private static void FormatRotationChoiceCardKey(in HotCard card, HotColdSidecar? cold,
        HotRules rules, ref string __result)
    {
        if (card.BaseStarCost <= 0 || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerEndlessRotationEntry == null || !HasRotationWaiver(in card, cold))
            return;

        // Deployment compares the native card's serialized modifiers, excluding the solver's waiver.
        HotCard nativeCard = card;
        nativeCard.CostModCount = 0;
        nativeCard.TempStarCostPacked = 0;
        nativeCard.Flags &= ~HotCardFlags.HasCostOverflow;
        HotColdSidecar? nativeCold = cold?.CostOverflow is { } overflow
            ? cold with { CostOverflow = Array.FindAll(overflow, item => item.CardUid != nativeCard.CardUid) }
            : cold;
        int energyCount = HotCostModifiers.GetEnergyModifierCount(in card, cold);
        for (int i = 0; i < energyCount; i++)
        {
            HotEnergyCostMod mod = HotCostModifiers.GetEnergyModifierAt(in card, cold, i);
            HotCostModifiers.AddEnergyModifier(ref nativeCard, ref nativeCold, mod.Amount,
                mod.IsAbsolute, mod.Expiration, mod.IsReduceOnly);
        }

        int starCount = HotCostModifiers.GetTempStarCostCount(in card, cold);
        for (int i = 0; i < starCount; i++)
        {
            HotTempStarCost cost = HotCostModifiers.GetTempStarCostAt(in card, cold, i);
            if (!IsRotationWaiver(cost))
                HotCostModifiers.AddTempStarCost(ref nativeCard, ref nativeCold, cost.Cost,
                    cost.ClearsWhenTurnEnds, cost.ClearsWhenCardIsPlayed);
        }

        __result = HotContinuationStamp.FormatChoiceCardKey(in nativeCard, nativeCold, rules);
    }

    private static void ApplyRotationStarWaiver(in HotCard card, HotColdSidecar? cold,
        HotRules rules, bool isInPlayablePile, ref int __result)
    {
        if (__result > 0 && isInPlayablePile && (card.Flags & HotCardFlags.HasStarCostX) == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PlayerEndlessRotationEntry != null && HasRotationWaiver(in card, cold))
            __result = 0;
    }
}
