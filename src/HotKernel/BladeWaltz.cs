using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallBladeWaltz(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.UpgradeCard),
            [typeof(CombatHotState).MakeByRefType(), typeof(HotRules), typeof(int), typeof(HotColdSidecar).MakeByRefType()]),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(RemoveBladeWaltzExhaustOnUpgrade)));
    }

    private static void RemoveBladeWaltzExhaustOnUpgrade(ref CombatHotState s, HotRules rules, int cardIdx, bool __result)
    {
        if (!__result || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return;

        ref HotCard card = ref s.Cards[cardIdx];
        if (rules.Cards[card.CardDefId].Entry == effects.Powers.BladeWaltzEntry)
            card.LocalKeywordsMask &= ~HotCardKeywordMask.Exhaust;
    }

    private static void ExecuteBladeWaltz(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int playOffsetInPlay, in HotCard card, HotCardDef def)
    {
        int damage = def.GetDamage(card.UpgradeLevel, card.Var0Delta);
        int hits = HotCombatEngine.GetNamedVarInt(in card, def, "Hits", 9);
        int intangible = HotCombatEngine.GetNamedVarInt(in card, def, "IntangiblePower", 1);
        HotCombatEngine.ExecuteRandomEnemiesAttack(ref s, ref cold, rules, scratch,
            s.PlayStart + playOffsetInPlay, damage, hits, powered: true);
        if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.IntangiblePower, intangible, isCardSource: true);
    }
}
