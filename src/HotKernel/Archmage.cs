using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record ArchmageEffect(string[] HashPrefix, string PlayerKey, int Ordinal, int Slot = -1);

    private static void ApplyArchmage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        in HotHookArgs args, ArchmageEffect effect)
    {
        if (args.ActorSlot != 0 || args.PlayIndex != 0 || args.IsAutoPlay
            || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length)
            return;
        HotCardDef source = rules.Cards[rules.Cards[args.CardDefId].CanonicalDefId];
        if (source.Type != CardType.Skill)
            return;

        int ordinal = s.RelicStates[effect.Slot].Current++;
        string[] salt = [effect.PlayerKey, "|", s.RoundNumber.ToString(), "|", ordinal.ToString(), "|", source.Entry];
        if (HextechStableRandom.IndexFromRawParts(100, [.. effect.HashPrefix, "|enemy-archmage-cost-up|", .. salt]) >= 33)
            return;

        Span<int> candidates = stackalloc int[HotLimits.MaxCards];
        List<string> keys = [];
        for (int i = 0; i < s.HandCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            if ((card.Flags & HotCardFlags.CostsX) != 0)
                continue;
            candidates[keys.Count] = i;
            keys.Add(rules.Cards[rules.Cards[card.CardDefId].CanonicalDefId].Entry);
        }
        if (keys.Count == 0)
            return;

        int pick = HextechStableRandom.IndexFromRawParts(keys.Count,
            [.. effect.HashPrefix, "|enemy-archmage-pick-card|", .. salt, "|", string.Join(",", keys)]);
        int cardIndex = candidates[pick];
        HotCombatEngine.EnsureCardUid(ref s, cardIndex);
        HotCostModifiers.AddEnergyModifier(ref s.Cards[cardIndex], ref cold, 1, isAbsolute: false,
            expiration: (int)(LocalCostModifierExpiration.EndOfTurn | LocalCostModifierExpiration.WhenPlayed),
            isReduceOnly: false);
    }
}
