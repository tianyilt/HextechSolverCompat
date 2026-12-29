using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool HasOpeningSerpentFormUpgrade(Player player)
        => HextechPlayerContextHelper.IsSilentPlayer(player)
            && player.Relics.Any(relic => relic is SerpentFormUpgradeRune && !relic.IsMelted);

    private static bool HasOpeningMythicFormUpgrade(Player player)
        => HextechPlayerContextHelper.IsFoolPlayer(player)
            && player.GetRelic<MythicFormUpgradeRune>() is { IsMelted: false };

    private static bool HasOpeningVoidFormUpgrade(Player player)
        => HextechPlayerContextHelper.IsRegentPlayer(player)
            && player.GetRelic<VoidFormUpgradeRune>() is { IsMelted: false };

    private static bool RequiresNativeOpeningForms(Player player, PlayerCombatState combat)
    {
        bool echo = player.GetRelic<EchoFormUpgradeRune>() is { IsMelted: false };
        bool serpent = HasOpeningSerpentFormUpgrade(player);
        bool mythic = HasOpeningMythicFormUpgrade(player);
        bool voidForm = HasOpeningVoidFormUpgrade(player);
        var eligible = combat.AllCards.Where(card => card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard)
            .Where(card => (echo && card is EchoForm) || (serpent && card is SerpentForm) || (mythic && card is MythicForm)
                || (voidForm && card is VoidForm))
            .ToArray();
        return eligible.Length > 1
            && !eligible.All(card => card is VoidForm && card.Enchantment == null && card.Affliction == null);
    }

    private static void PlayOpeningForm(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotCustomCardId form)
    {
        if (form == HotCustomCardId.VoidForm)
        {
            PlayOpeningVoidForms(ref s, ref cold, rules, scratch);
            return;
        }

        int formIndex = -1;
        for (int i = 0; i < s.ExhaustStart; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].CardId != form)
                continue;
            if (formIndex >= 0)
                throw new HotCapacityExceededException($"Multiple opening {form} cards require native setup.");
            formIndex = i;
        }

        if (formIndex < 0)
            return;

        int playIndex = HotPiles.MoveCard(ref s, formIndex, HotPileKind.Play, s.PlayCount);
        HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, playIndex);
    }

    private delegate bool CheckOpeningPlay(in CombatHotState s, in HotCard card, HotCardDef def,
        HotRules rules, bool isAutoPlay);

    private static readonly CheckOpeningPlay CanAutoPlayOpeningCard = AccessTools.MethodDelegate<CheckOpeningPlay>(
        AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CheckShouldPlayRestrictions"));

    private static void PlayOpeningVoidForms(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch)
    {
        Span<ushort> uids = stackalloc ushort[s.ExhaustStart];
        int count = 0;
        for (int index = 0; index < s.ExhaustStart;)
        {
            if (rules.Cards[s.Cards[index].CardDefId].CardId != HotCustomCardId.VoidForm)
            {
                index++;
                continue;
            }

            int moved = HotPiles.MoveCard(ref s, index, HotPileKind.Play, s.PlayCount);
            uids[count++] = HotCombatEngine.EnsureCardUid(ref s, moved);
        }
        if (count == 0)
            return;

        // Native batching combines plain Void Forms only when every card can be played.
        bool combine = count > 1;
        for (int i = 0; i < count && combine; i++)
        {
            int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uids[i]);
            ref readonly HotCard card = ref s.Cards[index];
            combine = (card.LocalKeywordsMask & HotCardKeywordMask.Unplayable) == 0
                && CanAutoPlayOpeningCard(in s, in card, rules.Cards[card.CardDefId], rules, true);
        }

        bool wasEndingTurn = HotCombatEngine.IsPlayerTurnEndRequested();
        try
        {
            int secondaryAmount = 0;
            if (combine)
            {
                for (int i = 1; i < count; i++)
                {
                    int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uids[i]);
                    HotCard card = s.Cards[index];
                    HotCardDef def = rules.Cards[card.CardDefId];
                    HotHookArgs args = new()
                    {
                        ActorSlot = 0,
                        TargetSlot = 0xFF,
                        CardIdx = index,
                        CardUid = uids[i],
                        CardDefId = card.CardDefId,
                        PlayCount = 1 + HotCombatEngine.GetEnchantedReplayCount(in card, rules),
                    };
                    if ((s.ActiveHookMask & (ulong)HotHookMask.ModifyCardPlayCount) != 0)
                        HotCombatEngine.DispatchHooks(ref s, ref cold, rules, scratch, HotHookMask.ModifyCardPlayCount, ref args);
                    secondaryAmount += HotRegentNecro.GetVarInt(in card, def, "VoidFormPower",
                        Math.Max(1, def.GetMagic(card.UpgradeLevel))) * Math.Max(0, args.PlayCount);
                }
            }

            bool played = false;
            for (int i = 0; i < (combine ? 1 : count) && !scratch.NeedsChoice; i++)
            {
                int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uids[i]);
                if (index >= 0)
                    played |= HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, index);
            }

            if (scratch.NeedsChoice)
                return;
            if (combine)
            {
                if (secondaryAmount > 0)
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                        HotPowerId.VoidFormPower, secondaryAmount, isCardSource: true);
                // Secondary Powers leave combat without firing a card-play event.
                for (int i = 1; i < count; i++)
                {
                    int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uids[i]);
                    if (index >= 0)
                        HotPiles.RemoveCard(ref s, index);
                }
                s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
            }

            if (played || secondaryAmount > 0)
            {
                int powerIndex = HotCombatEngine.FindPowerIndex(in s, 0, rules.GetPowerDefId(HotPowerId.VoidFormPower));
                if (powerIndex >= 0)
                    s.Powers[powerIndex].Aux0 = 999_999_999; // Native Void Form skips counting autoplay.
            }
        }
        finally
        {
            // Hextech suppresses Void Form's EndTurn call during its opening autoplay.
            if (!wasEndingTurn)
                HotCombatEngine.ClearPlayerTurnEndRequest();
        }
    }
}
