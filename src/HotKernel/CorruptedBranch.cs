using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record BranchPool(int Weight, string Key, ushort[] Cards);
    private sealed record CorruptedBranchEffect(string Entry, string PlayerKey, string[] HashPrefix, CardModel[] Pool)
    {
        public BranchPool[] Groups { get; set; } = [];
    }

    private static CorruptedBranchEffect CaptureCorruptedBranch(Player player, RelicModel relic)
    {
        var pool = CardFactory.FilterForCombat(
                player.Character.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint))
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(HextechStableRandom.CardKey, StringComparer.Ordinal).ToArray();
        if (pool.Any(card => card.GetType().Assembly != typeof(CardModel).Assembly))
            throw Unsupported("Corrupted Branch generation pool contains custom cards");
        var run = (RunState)player.RunState;
        return new(relic.Id.Entry, HextechStableRandom.PlayerKey(player),
            [run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()], pool);
    }

    private static void AddCorruptedBranchRules(HotRootBuilder.BuilderContext ctx, CorruptedBranchEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Corrupted Branch definition could not be captured");
        ctx.Relics[index] = new HotRelicDef
        {
            DefId = (ushort)index, Entry = effect.Entry, HookMask = HotHookMask.AfterCardExhausted,
            IsStateful = true, IsTracked = false, CanHealPlayer = false, CanGenerateUnknown = true,
        };

        (CardType Type, int Weight)[] weights = [(CardType.Attack, 40), (CardType.Skill, 20), (CardType.Power, 40)];
        effect.Groups = weights.Select(group => (group.Weight, Cards: effect.Pool.Where(card => card.Type == group.Type).ToArray()))
            .Where(group => group.Cards.Length > 0)
            .Select(group => new BranchPool(group.Weight, HextechStableRandom.CardPileKey(group.Cards),
                group.Cards.Select(ctx.EnsureCanonicalCardDef).ToArray())).ToArray();
        if (effect.Groups.Length == 0 && effect.Pool.Length > 0)
            effect.Groups = [new(0, HextechStableRandom.CardPileKey(effect.Pool),
                effect.Pool.Select(ctx.EnsureCanonicalCardDef).ToArray())];
    }

    private static void DispatchCorruptedBranch(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.ActorSlot != 0 || args.CardDefId == 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.CorruptedBranch is not { Groups.Length: > 0 } effect)
            return;

        HotActiveRelic active = rules.ActiveRelics[activeRelicIdx];
        if (rules.Relics[active.RelicDefId].Entry != effect.Entry)
            return;

        int ordinal = s.RelicStates[active.StateSlot].Current++;
        string[] salt = [.. effect.HashPrefix, "|", "corrupted-branch-exhaust", "|", effect.PlayerKey,
            "|", s.RoundNumber.ToString(), "|", ordinal.ToString(), "|", rules.Cards[args.CardDefId].Entry];
        BranchPool selected = effect.Groups[0];
        int total = effect.Groups.Sum(group => group.Weight);
        if (total > 0)
        {
            int roll = HextechStableRandom.IndexFromRawParts(total, [.. salt, "|", "card-type"]);
            foreach (BranchPool group in effect.Groups)
            {
                selected = group;
                if (roll < group.Weight)
                    break;
                roll -= group.Weight;
            }
        }
        int index = HextechStableRandom.IndexFromRawParts(selected.Cards.Length,
            [.. salt, "|", selected.Key, "|", "pool", "|", selected.Key]);
        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, selected.Cards[index], HotPileKind.Hand);
    }

    private static readonly HotCustomCardId[] EnemyStatusCards =
        [HotCustomCardId.Burn, HotCustomCardId.Dazed, HotCustomCardId.Slimed, HotCustomCardId.Wound, HotCustomCardId.Void];

    private sealed record EnemyCorruptedBranchEffect(string[] HashPrefix, string PlayerKey, int Ordinal, int Slot = -1);

    private static EnemyCorruptedBranchEffect CaptureEnemyCorruptedBranch(HextechMayhemModifier modifier, Player owner)
    {
        var run = (RunState)owner.RunState;
        int ordinal = HextechCombatProcTracker.GetPlayerRuneProcsInCombat(
            modifier.CombatTracking, owner, nameof(CorruptedBranchEnemyHex));
        return new([run.Rng.StringSeed, "|act:", run.CurrentActIndex.ToString(), "|floor:", run.TotalFloor.ToString()],
            HextechStableRandom.PlayerKey(owner), ordinal);
    }

    private static EnemyCorruptedBranchEffect AddEnemyCorruptedBranchRules(HotRootBuilder.BuilderContext ctx,
        ref CombatHotState hot, List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds,
        EnemyCorruptedBranchEffect effect)
    {
        EnsureEnemyStatusCards(ctx);
        int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
            "HEXTECH_COMPAT_ENEMY_CORRUPTED_BRANCH", HotHookMask.AfterCardExhausted, effect.Ordinal);
        return effect with { Slot = slot };
    }

    private static void EnsureEnemyStatusCards(HotRootBuilder.BuilderContext ctx)
    {
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Burn>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Dazed>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Slimed>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Wound>());
        ctx.EnsureCanonicalCardDef(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Void>());
    }

    private static void ApplyEnemyCorruptedBranch(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, EnemyCorruptedBranchEffect effect)
    {
        int ordinal = s.RelicStates[effect.Slot].Current++;
        int selected = HextechStableRandom.IndexFromRawParts(EnemyStatusCards.Length,
            [.. effect.HashPrefix, "|enemy-corrupted-branch-status|", effect.PlayerKey, "|", ordinal.ToString()]);
        ushort card = rules.GetCardDefId(EnemyStatusCards[selected]);
        HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, card, HotPileKind.Discard,
            dstOffset: -2, createdByPlayer: false);
    }
}
