using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallEnemyDualWield(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotMonsters), "ExecuteAttackHits"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(AdjustDualWieldAttack)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotMonsters), "ExecuteWaterfallExplode"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(SplitWaterfallDualWieldAttack)));
    }

    private static IEnumerable<CodeInstruction> AdjustDualWieldAttack(IEnumerable<CodeInstruction> instructions)
    {
        var damage = AccessTools.DeclaredMethod(typeof(HotMonsters), "AdjustMonsterMoveDamage");
        var hits = AccessTools.DeclaredMethod(typeof(HotMonsters), "ResolveAttackRepeats");
        var code = instructions.ToList();
        if (code.Count(instruction => instruction.Calls(damage)) != 2
            || code.Count(instruction => instruction.Calls(hits)) != 2)
            throw new InvalidOperationException("Could not locate the monster attack values for Dual Wield.");

        foreach (CodeInstruction instruction in code)
        {
            yield return instruction;
            if (instruction.Calls(damage) || instruction.Calls(hits))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge),
                    instruction.Calls(damage) ? nameof(DualWieldBaseDamage) : nameof(DualWieldHitCount)));
            }
        }
    }

    private static IEnumerable<CodeInstruction> SplitWaterfallDualWieldAttack(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int hit = code.FindIndex(instruction => instruction.operand is System.Reflection.MethodInfo method
            && method.DeclaringType == typeof(HotCombatEngine) && method.Name == nameof(HotCombatEngine.DealDamage));
        if (hit < 0)
            throw new InvalidOperationException("Could not locate the steam eruption attack for Dual Wield.");
        var replacement = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(DealDualWieldSteamDamage));
        var original = (System.Reflection.MethodInfo)code[hit].operand;
        if (!original.GetParameters().Select(parameter => parameter.ParameterType)
            .SequenceEqual(replacement.GetParameters().Select(parameter => parameter.ParameterType)))
            throw new InvalidOperationException("The steam eruption attack signature changed.");
        code[hit].operand = replacement;
        return code;
    }

    private static int DealDualWieldSteamDamage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte dealerSlot, byte targetSlot, int damage, bool isPoweredAttack)
    {
        int total = 0;
        int hits = DualWieldHitCount(1, rules);
        int perHit = DualWieldBaseDamage(damage, rules);
        for (int i = 0; i < hits && s.Player.CurrentHp > 0 && !scratch.NeedsChoice; i++)
            total += HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot, targetSlot, perHit, isPoweredAttack);
        return total;
    }

    private static int DualWieldBaseDamage(int damage, HotRules rules)
        => damage > 0 && HasEnemyDualWield(rules) ? damage / 2 + damage % 2 : damage;

    private static int DualWieldHitCount(int hits, HotRules rules)
        => HasEnemyDualWield(rules) ? hits * 2 : hits;

    private static bool HasEnemyDualWield(HotRules rules)
        => CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.Powers.EnemyDualWield;

    private static void ApplyPlayerDualWield(HotRules rules, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook == HotHookMask.ModifyCardPlayCount && args.ActorSlot == 0
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].Type == CardType.Attack
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PlayerDualWieldEntry is { } entry
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == entry)
            args.PlayCount++;
    }

    private static void ApplyPlayerEightPennyGate(HotRules rules, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook is not (HotHookMask.ModifyCardPlayCount or HotHookMask.ModifyCardPlayResultLocation)
            || args.ActorSlot != 0 || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].Type is not (CardType.Attack or CardType.Skill)
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PlayerEightPennyEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        if (hook == HotHookMask.ModifyCardPlayCount)
            args.PlayCount += effects.Powers.PlayerEightPennyReplays;
        else if (args.ResultPile != byte.MaxValue)
            args.ResultPile = (byte)HotPileKind.Exhaust;
    }
}
