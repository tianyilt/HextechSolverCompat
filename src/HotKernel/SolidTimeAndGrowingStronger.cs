using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record GrowingStrongerEffect(string Entry, string PlayerKey, string[] HashPrefix);

    private static GrowingStrongerEffect? CaptureGrowingStronger(Player owner)
    {
        var rune = owner.Relics.OfType<GrowingStrongerRune>().FirstOrDefault(relic => !relic.IsMelted);
        if (rune == null)
            return null;
        var run = (RunState)owner.RunState;
        return new(rune.Id.Entry, HextechStableRandom.PlayerKey(owner),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]);
    }

    private static void DefineGrowingStronger(HotRootBuilder.BuilderContext ctx, GrowingStrongerEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Growing Stronger definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterPowerAmountChanged, false);
    }

    private static void ApplyGrowingStronger(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterPowerAmountChanged || args.TargetSlot != 0 || args.Amount <= 0
            || args.PowerDefId == 0 || rules.Powers[args.PowerDefId].PowerId != HotPowerId.StrengthPower
            || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.GrowingStronger is not { } stronger
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != stronger.Entry)
            return;

        Span<int> candidates = stackalloc int[HotLimits.MaxCards];
        List<string> keys = [];
        for (int ordinal = 0; ordinal < args.Amount && s.HandCount > 0; ordinal++)
        {
            keys.Clear();
            int bestTier = -1;
            for (int i = 0; i < s.HandCount; i++)
            {
                ref HotCard card = ref s.Cards[i];
                bool hasBaseCost = card.BaseEnergyCost > 0 || card.BaseStarCost > 0;
                bool costs = ((card.Flags & HotCardFlags.CostsX) == 0
                        && HotCombatEngine.GetEffectiveEnergyCost(in s, in card, cold, rules) > 0)
                    || ((card.Flags & HotCardFlags.HasStarCostX) == 0
                        && HotCombatEngine.GetEffectiveStarCost(in s, in card, cold, rules) > 0);
                int tier = costs ? (hasBaseCost ? 3 : 2) : (hasBaseCost ? 1 : 0);
                if (tier < bestTier)
                    continue;
                if (tier > bestTier)
                {
                    bestTier = tier;
                    keys.Clear();
                }
                candidates[keys.Count] = i;
                keys.Add(rules.Cards[card.CardDefId].Entry);
            }

            string tierKey = bestTier switch
            {
                3 => "base-cost",
                2 => "global-cost",
                1 => "base-any",
                _ => "any",
            };
            int roll = HextechStableRandom.IndexFromRawParts(keys.Count,
                [.. stronger.HashPrefix, "|guinsoos-rageblade-free-card|", stronger.PlayerKey, "|",
                    s.RoundNumber.ToString(), "|", ordinal.ToString(), "|", args.Amount.ToString(), "|",
                    tierKey, "|", string.Join(",", keys)]);
            int chosen = candidates[roll];
            HotCombatEngine.EnsureCardUid(ref s, chosen);
            ref HotCard selected = ref s.Cards[chosen];
            if (rules.Cards[selected.CardDefId].BaseCost >= 0)
                HotCombatEngine.CostSetThisTurnOrUntilPlayed(ref selected, ref cold, 0);
            HotCostModifiers.AddTempStarCost(ref selected, ref cold, 0, clearsWhenTurnEnds: true, clearsWhenCardIsPlayed: true);
        }
    }

    private static void ApplyEnemySolidTime(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, in HotHookArgs args, PowerEffects powers)
    {
        if (args.ActorSlot != 0 || s.Player.CurrentHp <= 0 || args.CardDefId == 0
            || args.CardDefId >= rules.Cards.Length || rules.Cards[args.CardDefId].Type != CardType.Power)
            return;

        ushort defId = powers.HextechGalvanicDefId;
        bool hadGalvanic = HotCombatEngine.FindPowerIndex(in s, 0, defId) >= 0;
        HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, 0, byte.MaxValue, defId,
            powers.EnemySolidTimeAmount, isCardSource: true);
        int index = HotCombatEngine.FindPowerIndex(in s, 0, defId);
        if (hadGalvanic || index < 0 || scratch.NeedsChoice)
            return;

        byte affliction = rules.GetAfflictionDefId(HotAfflictionId.Galvanized);
        short amount = (short)Math.Min(s.Powers[index].Amount, short.MaxValue);
        for (int i = 0; i < s.TotalCardCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            if (card.AfflId == 0 && rules.Cards[card.CardDefId].Type == CardType.Power)
            {
                card.AfflId = affliction;
                card.AfflAmt = amount;
            }
        }
    }
}
