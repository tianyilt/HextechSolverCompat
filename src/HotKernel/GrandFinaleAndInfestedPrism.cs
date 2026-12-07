using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void AllowGrandFinaleWithDrawPile(HotRootBuilder.BuilderContext ctx)
    {
        var setCardId = AccessTools.PropertySetter(typeof(HotCardDef), nameof(HotCardDef.CardId))
            .CreateDelegate<Action<HotCardDef, HotCustomCardId>>();
        foreach (HotCardDef card in ctx.Cards)
        {
            if (card.CardId != HotCustomCardId.GrandFinale)
                continue;
            // Legality and rollout checks use CardId. ExecuteCardEffects uses CustomCardId.
            if (card.CustomCardId != HotCustomCardId.GrandFinale || card.OpCount != 0)
                throw Unsupported("Upgrade: Grand Finale requires the stock Grand Finale attack handler");
            setCardId(card, HotCustomCardId.None);
        }
    }

    private static PowerEffects DefineInfestedPrism(HotRootBuilder.BuilderContext ctx, PowerEffects powers)
    {
        ushort id = ctx.EnsurePowerDef(ModelDb.Power<HextechVitalSparkPower>());
        HotPowerDef original = ctx.Powers[id];
        const HotHookMask hooks = HotHookMask.AfterCardEnteredCombat | HotHookMask.AfterCardPlayed
            | HotHookMask.AfterPowerAmountChanged;
        ctx.Powers[id] = new HotPowerDef
        {
            DefId = id, Entry = original.Entry, Type = original.Type, StackType = original.StackType,
            HookMask = hooks, CanHealPlayer = false, HasRelevantTurnStartAmount = false,
            HasRelevantSkipDurationTick = false, SetupWeight = 0, OrderedVarNames = original.OrderedVarNames,
            DefaultVarValues = original.DefaultVarValues,
        };
        ctx.EnsurePowerDef(ModelDb.Power<TaintedPower>());
        return powers with { PrismPowerDefId = id };
    }

    private static bool DispatchPrismPower(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, int powerIdx, HotPowerDef def, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.AfterCardEnteredCombat or HotHookMask.AfterCardPlayed)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || def.DefId == 0 || def.DefId != effects.Powers.PrismPowerDefId)
            return false;

        HotPower power = s.Powers[powerIdx];
        if (power.OwnerSlot != 0 || power.Amount <= 0 || args.CardIdx < 0 || args.CardIdx >= s.TotalCardCount)
            return true;

        byte tainted = rules.GetAfflictionDefId(HotAfflictionId.Tainted);
        ref HotCard card = ref s.Cards[args.CardIdx];
        if (hook == HotHookMask.AfterCardEnteredCombat)
            SetPrismTaint(ref card, rules, tainted, power.Amount + NativeVitalSparkAmount(in s, rules));
        else if (tainted != 0 && card.AfflId == tainted)
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0xFF, HotPowerId.TaintedPower, power.Amount);
        return true;
    }

    private static void RefreshPrismTaint(ref CombatHotState s, HotRules rules, HotHookMask hook, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterPowerAmountChanged || args.PowerDefId == 0
            || args.PowerDefId >= rules.Powers.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PrismPowerDefId == 0)
            return;

        if (args.PowerDefId == effects.Powers.PrismPowerDefId
            || rules.Powers[args.PowerDefId].PowerId == HotPowerId.VitalSparkPower)
            SyncPrismTaint(ref s, rules, effects.Powers.PrismPowerDefId);
    }

    private static void RestorePrismTaint(ref CombatHotState s, HotRules rules, HotAfflictionId targetAffliction)
    {
        if (targetAffliction == HotAfflictionId.Tainted
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PrismPowerDefId != 0)
            SyncPrismTaint(ref s, rules, effects.Powers.PrismPowerDefId);
    }

    private static void SyncPrismTaint(ref CombatHotState s, HotRules rules, ushort prismDefId)
    {
        int amount = HotCombatEngine.GetPowerAmount(in s, 0, prismDefId);
        byte tainted = rules.GetAfflictionDefId(HotAfflictionId.Tainted);
        if (amount <= 0 || tainted == 0)
            return;

        amount += NativeVitalSparkAmount(in s, rules);
        for (int i = 0; i < s.TotalCardCount; i++)
            SetPrismTaint(ref s.Cards[i], rules, tainted, amount);
    }

    private static int NativeVitalSparkAmount(in CombatHotState s, HotRules rules)
    {
        int amount = 0;
        for (int i = 0; i < s.PowerCount; i++)
        {
            HotPower power = s.Powers[i];
            if (rules.Powers[power.PowerDefId].PowerId == HotPowerId.VitalSparkPower)
                amount += power.Amount;
        }
        return amount;
    }

    private static void SetPrismTaint(ref HotCard card, HotRules rules, byte tainted, int amount)
    {
        if (tainted != 0 && rules.Cards[card.CardDefId].Type == CardType.Skill
            && (card.AfflId == 0 || card.AfflId == tainted))
        {
            card.AfflId = tainted;
            card.AfflAmt = (byte)Math.Clamp(amount, 0, byte.MaxValue);
        }
    }
}
