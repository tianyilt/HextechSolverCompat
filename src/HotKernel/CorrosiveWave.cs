using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallCardExhaustUpgrades(Harmony harmony)
    {
        var patch = new HarmonyMethod(typeof(HotKernelBridge), nameof(IncludeUpgradedCardExhaust));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ResolveMovedCardInPlay"), transpiler: patch);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "MoveCardToResultPileWithoutPlaying"), transpiler: patch);
    }

    private static IEnumerable<CodeInstruction> IncludeUpgradedCardExhaust(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.DeclaredField(typeof(HotCard), nameof(HotCard.LocalKeywordsMask));
        var keywords = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(GetCorrosiveWavePlayKeywords));
        var code = instructions.ToList();
        int index = Enumerable.Range(0, code.Count).Single(i => code[i].LoadsField(field));
        CodeInstruction original = code[index];
        code[index] = new CodeInstruction(OpCodes.Ldarg_2).MoveLabelsFrom(original).MoveBlocksFrom(original);
        code.Insert(index + 1, new CodeInstruction(OpCodes.Call, keywords));
        return code;
    }

    private static HotCardKeywordMask GetCorrosiveWavePlayKeywords(ref HotCard card, HotRules rules)
    {
        var id = rules.Cards[card.CardDefId].CardId;
        if (id is HotCustomCardId.CorrosiveWave or HotCustomCardId.SovereignBlade
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && (id == HotCustomCardId.CorrosiveWave ? effects.Powers.CorrosiveWaveUpgrade : effects.Powers.MyriadSwordsEntry != null))
            return card.LocalKeywordsMask | HotCardKeywordMask.Exhaust;
        return card.LocalKeywordsMask;
    }
}
