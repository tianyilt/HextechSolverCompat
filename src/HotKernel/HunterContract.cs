using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static bool _playingHunterSnakebite;

    private static bool IsHunterContract(RelicModel relic) => IsAbyssalContract(relic, 2);

    private static HotRelicState CaptureHunterContractState(RelicModel relic)
        => new()
        {
            Current = (int)AccessTools.DeclaredField(relic.GetType(), "HunterSkillsPlayedThisCombat").GetValue(relic)!,
        };

    private static void DefineHunterContract(HotRootBuilder.BuilderContext ctx, string entry)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == entry);
        if (index < 0)
            throw Unsupported("Hunter Abyssal Contract definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry,
            HotHookMask.AfterCardPlayed | HotHookMask.ModifyEnergyCost, true);
    }

    private static void ApplyHunterContract(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx, in HotHookArgs args)
    {
        if (_playingHunterSnakebite || scratch.NeedsChoice || args.ActorSlot != 0 || args.CardDefId == 0
            || args.CardDefId >= rules.Cards.Length || rules.Cards[args.CardDefId].Type != CardType.Skill
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.HunterContractEntry is not { } entry)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != entry)
            return;

        ref int skills = ref s.RelicStates[relic.StateSlot].Current;
        if (++skills < 2)
            return;
        skills -= 2;

        // Live AllCards enumerates hand, draw, and discard before the excluded piles.
        int end = s.DiscardStart + s.DiscardCount;
        for (int i = 0; i < end; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].CardId != HotCustomCardId.Snakebite)
                continue;

            _playingHunterSnakebite = true;
            try
            {
                int index = HotPiles.MoveCard(ref s, i, HotPileKind.Play, s.PlayCount);
                HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, index);
            }
            finally
            {
                _playingHunterSnakebite = false;
            }
            return;
        }
    }
}
