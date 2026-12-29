using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallEnlightenment(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "GetEffectiveEnergyCost"),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ApplyEnemyEnergyCostModifiers)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplaceEnergyCostPowerIndexer)));
        Patch(harmony, typeof(HotMonsters), "ResolveReviveMove", postfix: nameof(ApplyTestSubjectRevivalEffects));
    }

    private static IEnumerable<CodeInstruction> ReplaceEnergyCostPowerIndexer(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        // Redirect this calculation to a temporary card so existing cost modifiers run in order.
        LocalBuilder adjustedCard = generator.DeclareLocal(typeof(HotCard));
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Ldarg_3);
        yield return new CodeInstruction(OpCodes.Call,
            AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(PrepareEnemyCostCard)));
        yield return new CodeInstruction(OpCodes.Stloc, adjustedCard);
        yield return new CodeInstruction(OpCodes.Ldloca, adjustedCard);
        yield return new CodeInstruction(OpCodes.Starg, (short)1);

        // MonoMod cannot emit the readonly span indexer's required return modifier.
        MethodInfo indexer = AccessTools.PropertyGetter(typeof(ReadOnlySpan<HotPower>), "Item");
        MethodInfo readPower = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReadEnergyCostPower));
        int replacements = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(indexer))
            {
                instruction.operand = readPower;
                replacements++;
            }
            yield return instruction;
        }

        if (replacements != 1)
            throw new InvalidOperationException("Could not locate the energy-cost power indexer.");
    }

    private static ref HotPower ReadEnergyCostPower(in ReadOnlySpan<HotPower> powers, int index)
        => ref Unsafe.AsRef(in powers[index]);

    private static HotCard PrepareEnemyCostCard(in HotCard card, HotRules rules)
    {
        HotCard adjusted = card;
        if (card.BaseEnergyCost is >= 0 and < sbyte.MaxValue
            && (card.Flags & HotCardFlags.CostsX) == 0
            && rules.Cards[card.CardDefId].Type is CardType.Status or CardType.Curse
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.EnemyBlueCandleMedkit)
            adjusted.BaseEnergyCost += BlueCandleMedkitEnemyHex.CostIncrease;
        return adjusted;
    }

    private static void ApplyTestSubjectRevivalEffects(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte dealerSlot, HotMonsterId monsterId, string moveId)
    {
        if (monsterId != HotMonsterId.TestSubject || moveId != "RESPAWN_MOVE"
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        ref HotCreature enemy = ref HotCombatEngine.GetCreatureRef(ref s, dealerSlot);
        ApplyGlassCannonOpeningHp(ref enemy, effects.Powers);
        if (!effects.Powers.EnemySkulkingColony
            || HotCombatEngine.GetPowerAmountById(in s, rules, dealerSlot, HotPowerId.HardenedShellPower) > 0)
            return;

        int maxHp = HotCombatEngine.GetCreatureRef(ref s, dealerSlot).MaxHp;
        int shell = Math.Max(12, (int)Math.Floor(maxHp * 0.6m));
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, dealerSlot, dealerSlot,
            HotPowerId.HardenedShellPower, shell);
    }

    private static void ApplyEnemyEnergyCostModifiers(in CombatHotState s, in HotCard card, HotRules rules, bool isInPlayablePile, ref int __result)
    {
        if (card.BaseEnergyCost < 0 || (card.Flags & HotCardFlags.CostsX) != 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        if (effects.Powers.HunterContractEntry != null && rules.Cards[card.CardDefId].CardId == HotCustomCardId.Snakebite)
            __result = Math.Max(0, __result - 1);

        if (__result > 0 && effects.Powers.EnemyAttackCostSlot >= 0
            && rules.Cards[card.CardDefId].Type == MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack
            && HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Hand, card.CardUid) >= 0)
        {
            int nextAttack = s.RelicStates[effects.Powers.EnemyAttackCostSlot].Current + 1;
            if ((effects.Enemy & EnemyEffects.TwiceThrice) != 0 && nextAttack % 3 == 0)
                __result *= 2;
            if (effects.Powers.EnemyLightEmUp && nextAttack % 4 == 0)
                __result *= 2;
        }

        if (effects.Powers.BigKnife && IsBigKnifeBladeInHandOrPlay(in s, in card, rules))
            __result = 0;
        if (IsBlankCheckCard(rules, card.CardDefId, effects.Powers.BlankCheck)
            || HasAvailableTriPrism(in s, rules, card.CardDefId, effects.Powers.TriPrism))
            __result = 0;
        if (isInPlayablePile && effects.Powers.PlayerBlueCandleEntry != null && IsBlueCandleCard(rules, card.CardDefId))
            __result = 0;
        if (__result == 0 && (effects.Enemy & EnemyEffects.Enlightenment) != 0)
            __result = 1;
    }

    private static void ApplyMiserableFate(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int divisor)
    {
        for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
        {
            byte enemySlot = s.ActiveEnemyRoster[i];
            ref readonly HotCreature enemy = ref s.Enemies[enemySlot].Vital;
            if ((enemy.Flags & HotCreatureFlags.Alive) == 0)
                continue;

            int block = MiserableFateEnemyHex.ResolveBlock(enemy.MaxHp, enemy.CurrentHp, divisor);
            if (block > 0)
                HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, (byte)(3 + enemySlot),
                    block, isCardBlock: false);
        }
    }
}
