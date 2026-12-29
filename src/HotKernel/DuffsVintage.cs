using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallDuffsVintage(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "RunPlayerTurnEnd"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(IncludeDuffsVintageInHandRetention)));
    }

    private static IEnumerable<CodeInstruction> IncludeDuffsVintageInHandRetention(IEnumerable<CodeInstruction> instructions)
    {
        var hasRelic = AccessTools.DeclaredMethod(typeof(HotRules), nameof(HotRules.HasRelic));
        var retain = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(HasHandRetentionRelic));
        CodeInstruction[] code = instructions.ToArray();
        int index = Enumerable.Range(1, code.Length - 1).Single(i =>
            code[i].Calls(hasRelic) && code[i - 1].LoadsConstant((long)HotRelicId.RunicPyramid));
        code[index].operand = retain;
        code[index].opcode = System.Reflection.Emit.OpCodes.Call;
        return code;
    }

    private static bool HasHandRetentionRelic(HotRules rules, HotRelicId relic)
        => rules.HasRelic(relic) || (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && (effects.Powers.DuffsVintageEntry != null || effects.Powers.EnemyDuffsVintageThreshold > 0));

    private static void ApplyEnemyDuffsVintage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, int threshold)
    {
        for (int i = 0; i < s.HandCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            if ((card.Flags & HotCardFlags.CostsX) != 0)
                continue;

            HotCombatEngine.EnsureCardUid(ref s, i);
            int cost = Math.Max(0, HotCombatEngine.GetEffectiveEnergyCost(in s, in card, cold, rules));
            if (cost <= threshold)
                HotCostModifiers.AddEnergyModifier(ref card, ref cold, checked((short)(cost + 1)),
                    isAbsolute: true, expiration: (int)LocalCostModifierExpiration.WhenPlayed, isReduceOnly: false);
        }
    }

    private static void ApplyDuffsVintage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.BeforeTurnEnd || args.Side != HotCombatSide.Player
            || s.Player.CurrentHp <= 0 || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.DuffsVintageEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int reduction = effects.Powers.DuffsVintageReduction;
        for (int i = 0; i < s.HandCount; i++)
        {
            ref HotCard card = ref s.Cards[i];
            HotCombatEngine.EnsureCardUid(ref s, i);
            if ((card.Flags & HotCardFlags.CostsX) == 0)
            {
                int cost = HotCostModifiers.GetLocalEnergyCost(in card, cold);
                HotCostModifiers.AddEnergyModifier(ref card, ref cold, checked((short)Math.Max(0, cost - reduction)),
                    isAbsolute: true, expiration: (int)LocalCostModifierExpiration.WhenPlayed, isReduceOnly: true);
            }

            if ((card.Flags & HotCardFlags.HasStarCostX) == 0)
            {
                int starCost = HotCostModifiers.GetEffectiveStarCost(in card, cold);
                if (starCost > 0)
                    HotCostModifiers.AddTempStarCost(ref card, ref cold, Math.Max(0, starCost - reduction),
                        clearsWhenTurnEnds: false, clearsWhenCardIsPlayed: true);
            }
        }
    }
}
