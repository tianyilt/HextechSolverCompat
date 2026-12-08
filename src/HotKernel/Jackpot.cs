using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private delegate HotCard CreateJackpotCard(ref CombatHotState state, HotCardDef definition, bool upgraded);
    private static CreateJackpotCard _createJackpotCard = null!;

    private static void InstallJackpotUpgrade(Harmony harmony)
    {
        _createJackpotCard = AccessTools.MethodDelegate<CreateJackpotCard>(
            AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CreateFreshCard"));
        Patch(harmony, typeof(HotCombatEngine), "GenerateRandomFromPoolWithReplacement",
            prefix: nameof(GenerateUpgradedJackpotCards));
    }

    private static bool GenerateUpgradedJackpotCards(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, ushort[] pool, int count, bool upgraded, bool zeroCostOnly)
    {
        // Jackpot is the generator's only caller that requests the zero-cost filter.
        if (!zeroCostOnly || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.JackpotUpgrade)
            return true;

        if (count <= 0 || pool.Length == 0)
            return false;

        Span<ushort> candidates = pool.Length <= 512 ? stackalloc ushort[pool.Length] : new ushort[pool.Length];
        int candidateCount = 0;
        foreach (ushort id in pool)
        {
            if (id != 0 && id < rules.Cards.Length && HotCombatEngine.IsCombatGeneratableCard(rules.Cards[id]))
                candidates[candidateCount++] = id;
        }
        if (candidateCount == 0)
            return false;

        Span<ushort> rolled = count <= HotLimits.MaxStackAllocElements ? stackalloc ushort[count] : new ushort[count];
        for (int i = 0; i < count; i++)
            rolled[i] = candidates[HotRng.NextInt(ref s.Rng[(int)HotRngStream.CombatCardGeneration], candidateCount)];

        for (int i = 0; i < count && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
        {
            HotCard card = _createJackpotCard(ref s, rules.Cards[rolled[i]], upgraded);
            HotPotions.SetCardFreeThisCombat(ref card, ref cold);
            HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in card, HotPileKind.Hand,
                dstOffset: -1, createdByPlayer: true);
        }
        return false;
    }
}
