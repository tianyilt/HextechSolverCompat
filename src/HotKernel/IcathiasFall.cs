using CombatSolver;
using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record IcathiasFallEffect(string Entry, int Goal, decimal DamageMultiplier);
    private const byte IcathiasFallGrowthBit = 1 << 2;
    private static GrowthSourceHandle _icathiasFallGrowth;

    private static void RegisterIcathiasFallGrowth()
    {
        _icathiasFallGrowth = GrowthSourceMirrors.Register("HextechSolverCompat.IcathiasFall",
            () => ModelDb.Card<Apotheosis>(),
            card => !card.IsCanonical && card.Owner?.GetRelic<IcathiasFallQuestRune>()
                is { IsMelted: false, SavedQuestCompleted: false },
            _ => "Icathia's Fall",
            _ => GrowthOpportunityTarget.Bounded(1));
    }

    private static IcathiasFallEffect? CaptureIcathiasFall(IcathiasFallQuestRune? rune)
        => rune is { IsMelted: false }
            ? new(rune.Id.Entry, rune.DynamicVars["BlockNeeded"].IntValue,
                rune.DynamicVars["DamageMultiplier"].BaseValue)
            : null;

    private static void DefineIcathiasFall(HotRootBuilder.BuilderContext ctx, IcathiasFallEffect quest)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == quest.Entry);
        if (index < 0)
            throw Unsupported("Icathia's Fall definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, quest.Entry, HotHookMask.AfterDamageReceived, true);
    }

    private static void ApplyIcathiasFall(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.TargetSlot != 0 || s.Player.CurrentHp <= 0 || args.ActorSlot < 3
            || !HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot) || args.BlockedDamage <= 0
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.IcathiasFall is not { } quest)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != quest.Entry)
            return;

        ref HotRelicState state = ref s.RelicStates[relic.StateSlot];
        if (state.PreviousOrAux != 0)
        {
            if (args.IsPoweredAttack && s.Enemies[args.ActorSlot - 3].Vital.CurrentHp > 0)
            {
                int damage = (int)Math.Clamp(decimal.Truncate(args.BlockedDamage * quest.DamageMultiplier), 0, int.MaxValue);
                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0, args.ActorSlot, damage, isPoweredAttack: false);
            }
            return;
        }

        state.Current = (int)Math.Min(quest.Goal, (long)state.Current + args.BlockedDamage);
        if (state.Current >= quest.Goal)
        {
            state.PreviousOrAux = 1;
            s.PadCore3 |= IcathiasFallGrowthBit;
        }
    }
}
