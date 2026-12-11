using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record KingdomArmyEffect(string Entry, string PlayerKey, string[] HashPrefix);

    private static readonly FieldInfo KingdomArmyOrdinal =
        AccessTools.DeclaredField(typeof(KingdomArmyRune), "_generatedMinionsThisCombat");
    [ThreadStatic] private static HashSet<byte>? _generatingKingdomArmy;

    private static KingdomArmyEffect? CaptureKingdomArmy(Player owner)
    {
        if (owner.GetRelic<KingdomArmyRune>() is not { IsMelted: false } rune)
            return null;

        var run = (RunState)owner.RunState;
        return new(rune.Id.Entry, HextechStableRandom.PlayerKey(owner),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()]);
    }

    private static void DefineKingdomArmy(HotRootBuilder.BuilderContext ctx, KingdomArmyEffect army)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == army.Entry);
        if (index < 0)
            throw Unsupported("Kingdom Army definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, army.Entry, HotHookMask.None, true);
        ctx.EnsureCanonicalCardDef(ModelDb.Card<SovereignBlade>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MinionStrike>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MinionDiveBomb>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MinionSacrifice>());
    }

    private static void GenerateKingdomArmyMinion(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int amount)
    {
        if (amount <= 0 || scratch.NeedsChoice || s.Player.CurrentHp <= 0 || HotCombatEngine.IsOverOrEnding(in s)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.KingdomArmy is not { } army)
            return;

        foreach (HotActiveRelic relic in rules.ActiveRelics)
        {
            if (scratch.NeedsChoice)
                return;
            if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != army.Entry)
                continue;

            var generating = _generatingKingdomArmy ??= [];
            if (!generating.Add(relic.StateSlot))
                continue;
            try
            {
                int ordinal = s.RelicStates[relic.StateSlot].Current++;
                int roll = HextechStableRandom.IndexFromRawParts(3,
                    [.. army.HashPrefix, "|kingdom-army|", army.PlayerKey, "|round|", s.RoundNumber.ToString(),
                        "|ordinal|", ordinal.ToString()]);
                var id = roll switch
                {
                    0 => HotCustomCardId.MinionStrike,
                    1 => HotCustomCardId.MinionDiveBomb,
                    _ => HotCustomCardId.MinionSacrifice,
                };
                HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, rules.GetCardDefId(id),
                    HotPileKind.Hand, dstOffset: -1, createdByPlayer: true);
            }
            finally
            {
                generating.Remove(relic.StateSlot);
            }
        }
    }
}
