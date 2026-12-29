using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private delegate void ReapplyDowngradeEnchantment(ref HotCard card, HotRules rules);

    private static readonly ReapplyDowngradeEnchantment ReapplyEnemyApotheosisEnchantment =
        AccessTools.MethodDelegate<ReapplyDowngradeEnchantment>(
            AccessTools.DeclaredMethod(typeof(HotMonsters), "ReapplyEnchantmentOnDowngrade"));

    private static void ApplyEnemyApotheosis(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, ushort cardUid)
    {
        int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, cardUid);
        if (index < 0 || s.Cards[index].UpgradeLevel == 0)
            return;

        ref HotCard card = ref s.Cards[index];
        HotCardDef def = rules.Cards[card.CardDefId];
        card.UpgradeLevel--;
        card.BaseEnergyCost = def.BaseCost;
        card.BaseStarCost = def.BaseStarCost;
        card.LocalKeywordsMask = ((HotCardKeywordMask)def.BaseKeywords | card.KeywordsAddedOutsideMask)
            & ~card.KeywordsRemovedOutsideMask;

        // These native AfterDowngraded overrides restore growth after the dynamic vars reset.
        if (def.CardId is not (HotCustomCardId.Claw or HotCustomCardId.GeneticAlgorithm
            or HotCustomCardId.KinglyPunch or HotCustomCardId.Maul or HotCustomCardId.Rampage
            or HotCustomCardId.ShowOff or HotCustomCardId.SovereignBlade or HotCustomCardId.TheBall
            or HotCustomCardId.TheScythe or HotCustomCardId.Thrash))
        {
            card.Var0Delta = 0;
            card.Var1Delta = 0;
            HotColdSidecar.SetDecimalVarDelta(ref cold, cardUid, 0);
        }
        if (card.UpgradeLevel > 0)
        {
            card.BaseEnergyCost = def.UpgradedCost;
            HotCombatEngine.ApplyUpgradeKeywords(ref card, def.CardId);
            if (def.CardId == HotCustomCardId.DingyDagger)
            {
                int level = card.UpgradeLevel;
                card.Var0Delta = (short)(3 * level + level * (level + 1) / 2
                    - (def.UpgradedDamage - def.BaseDamage));
            }
        }

        ReapplyEnemyApotheosisEnchantment(ref card, rules);
    }
}
