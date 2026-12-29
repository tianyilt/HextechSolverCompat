using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool IsSponsorEvolution(EnchantmentModel enchantment)
    {
        var type = enchantment.GetType();
        return type.FullName == "HextechRunesSponsorPack.Evolution"
            && type.Assembly.GetName().Name == "HextechRunesSponsorPack";
    }

    private static bool CheckSponsorEvolution(EnchantmentModel enchantment)
    {
        ValidateSponsorPackBinary(enchantment);
        var card = enchantment.Card;
        // The hot state carries deltas for Damage and Block. Leave cards with other
        // affected variables on the existing unsupported-model path.
        return card.Type switch
        {
            CardType.Attack => card.DynamicVars.Values.OfType<DamageVar>().Any(v => v.Name != "Damage"),
            CardType.Skill => card.DynamicVars.Values.OfType<BlockVar>().Any(v => v.Name != "Block"),
            _ => false,
        };
    }

    private static bool HasEvolution(HotRules rules, in HotCard card)
        => card.EnchId != 0 && rules.Enchantments[card.EnchId].Entry == "EVOLUTION";

    private static void InstallEvolutionForge(Harmony harmony)
        => Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.ExecuteEnchantmentAfterPlay),
            postfix: nameof(ApplyEvolutionGrowth));

    private static void ApplyEvolutionGrowth(ref CombatHotState s, HotRules rules, int cardIdx)
    {
        if ((uint)cardIdx >= s.TotalCardCount)
            return;
        ref HotCard card = ref s.Cards[cardIdx];
        if (!HasEvolution(rules, in card))
            return;

        HotCardDef def = rules.Cards[card.CardDefId];
        switch (def.Type)
        {
            case CardType.Attack when def.OrderedVarNames.Contains("Damage"):
                card.Var0Delta = (short)Math.Min(short.MaxValue, card.Var0Delta + 2);
                break;
            case CardType.Skill when def.OrderedVarNames.Contains("Block"):
                card.Var1Delta = (short)Math.Min(short.MaxValue, card.Var1Delta + 2);
                break;
            case CardType.Power when (card.Flags & HotCardFlags.CostsX) == 0 && card.BaseEnergyCost > 0:
                card.BaseEnergyCost--;
                break;
        }
    }
}
