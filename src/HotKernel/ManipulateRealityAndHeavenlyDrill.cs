using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private delegate HotCard CreateGeneratedCard(ref CombatHotState s, HotCardDef def, bool upgraded);
    private static readonly CreateGeneratedCard CreateFreshCombatCard =
        AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CreateFreshCard").CreateDelegate<CreateGeneratedCard>();

    private static void InstallManipulateReality(Harmony harmony)
    {
        MethodInfo add = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.AddGeneratedFixedCard)
                && method.GetParameters().Length == 9);
        harmony.Patch(add, postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(DuplicateEnemyStatus)));
    }

    private static void DuplicateEnemyStatus(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, ushort cardDefId, HotPileKind dstPile,
        int dstOffset, bool upgraded, bool createdByPlayer, int __result)
    {
        if (createdByPlayer || __result < 0 || scratch.NeedsChoice
            || rules.Cards[cardDefId].Type != CardType.Status
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (effects.Enemy & EnemyEffects.ManipulateReality) == 0)
            return;

        HotCard copy = CreateFreshCombatCard(ref s, rules.Cards[cardDefId], upgraded);
        HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in copy,
            dstPile, dstOffset, createdByPlayer: false);
    }

    private static void UpgradeManipulatedCard(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, byte activeRelicIdx, in HotHookArgs args)
    {
        if (activeRelicIdx >= rules.ActiveRelics.Length || args.CardUid == 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerManipulateRealityEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, args.CardUid);
        if (index >= 0)
            HotCombatEngine.UpgradeCard(ref s, rules, index, ref cold);
    }

    private static void ApplyHeavenlyDrill(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterCardPlayed || args.ActorSlot != 0 || args.EnergySpent < 6
            || args.TargetSlot < 3 || args.CardDefId == 0 || args.CardIdx < 0 || scratch.NeedsChoice
            || !HotCombatEngine.IsValidEnemyTarget(in s, args.TargetSlot - 3)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.HeavenlyDrillEntry is not { } entry || activeRelicIdx >= rules.ActiveRelics.Length
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        HotCardDef def = rules.Cards[args.CardDefId];
        if (def.CardId != HotCustomCardId.HeavenlyDrill)
            return;

        ref readonly HotCard card = ref s.Cards[args.CardIdx];
        int normalMultiplier = args.EnergySpent >= HotRegentNecro.GetVarInt(in card, def, "Energy", 4) ? 2 : 1;
        int damage = def.GetDamage(card.UpgradeLevel, card.Var0Delta);
        HotCombatEngine.ExecuteDealerSingleTargetAttack(ref s, ref cold, rules, scratch, 0, args.CardIdx,
            args.CardDefId, args.TargetSlot - 3, damage, args.EnergySpent * (3 - normalMultiplier), powered: true);
    }
}
