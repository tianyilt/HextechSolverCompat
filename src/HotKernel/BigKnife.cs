using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallBigKnife(Harmony harmony)
    {
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.AddGeneratedCardInstance),
            prefix: nameof(ReplaceGeneratedShiv));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.GetEffectiveCardTargetType),
            postfix: nameof(ApplyBigKnifeTarget));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.GetEffectiveStarCost)),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ApplyBigKnifeStarCost)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplaceEnergyCostPowerIndexer)));
    }

    private static void DefineBigKnife(HotRootBuilder.BuilderContext ctx)
    {
        ctx.EnsureCanonicalCardDef(ModelDb.Card<Shiv>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<SovereignBlade>());
        var setter = AccessTools.PropertySetter(typeof(HotCardDef), nameof(HotCardDef.IsShivTag))
            .CreateDelegate<Action<HotCardDef, bool>>();
        foreach (HotCardDef def in ctx.Cards)
            if (def.CardId == HotCustomCardId.SovereignBlade)
                setter(def, true);
    }

    private static bool ReplaceGeneratedShiv(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, in HotCard card, HotPileKind dstPile, int dstOffset, bool createdByPlayer, ref int __result)
    {
        if (card.CardDefId == 0 || card.CardDefId >= rules.Cards.Length
            || rules.Cards[card.CardDefId].CardId != HotCustomCardId.Shiv || HotCombatEngine.IsOverOrEnding(in s)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) || !effects.Powers.BigKnife)
            return true;

        HotCardDef def = rules.Cards[rules.GetCardDefId(HotCustomCardId.SovereignBlade)];
        bool upgraded = card.UpgradeLevel > 0 && def.MaxUpgradeLevel > 0;
        HotCard blade = new()
        {
            CardDefId = def.DefId,
            CardUid = card.CardUid != 0 ? card.CardUid : s.NextCardUid++,
            UpgradeLevel = upgraded ? (byte)1 : (byte)0,
            BaseEnergyCost = upgraded ? def.UpgradedCost : def.BaseCost,
            BaseStarCost = def.BaseStarCost,
            LocalKeywordsMask = (HotCardKeywordMask)def.BaseKeywords,
            Flags = HotCardFlags.ExhaustOnNextPlay,
        };
        HotCombatEngine.ApplyCardKeywordOutsideUpgrade(ref blade, HotCardKeywordMask.Exhaust);
        HotCombatEngine.SetCardToFreeThisTurn(ref blade, ref cold);
        __result = HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in blade,
            dstPile, dstOffset, createdByPlayer);
        return false;
    }

    private static bool IsBigKnifeBladeInHandOrPlay(in CombatHotState s, in HotCard card, HotRules rules)
        => rules.Cards[card.CardDefId].CardId == HotCustomCardId.SovereignBlade
            && (HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Hand, card.CardUid) >= 0
                || HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid) >= 0);

    private static void ApplyBigKnifeStarCost(in CombatHotState s, in HotCard card, HotRules rules, bool isInPlayablePile, ref int __result)
    {
        if (isInPlayablePile && (card.Flags & HotCardFlags.HasStarCostX) == 0
            && IsBlueCandleCard(rules, card.CardDefId) && IsPlayerBlueCandleActive(rules))
            __result = 0;
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? prismEffects)
            && (IsBlankCheckCard(rules, card.CardDefId, prismEffects.Powers.BlankCheck)
                || HasAvailableTriPrism(in s, rules, card.CardDefId, prismEffects.Powers.TriPrism)))
            __result = 0;
        if (__result > 0 && (card.Flags & HotCardFlags.HasStarCostX) == 0
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.Powers.BigKnife
            && IsBigKnifeBladeInHandOrPlay(in s, in card, rules))
            __result = 0;
    }

    private static void ApplyBigKnifeTarget(in CombatHotState s, HotCardDef def, HotRules rules, ref TargetType __result)
    {
        if (def.CardId == HotCustomCardId.SovereignBlade
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.Powers.BigKnife
            && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.FanOfKnivesPower) > 0)
            __result = TargetType.AllEnemies;
    }
}
