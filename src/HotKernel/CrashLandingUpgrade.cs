using CombatSolver.HotKernel;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static bool PlayUpgradedCrashLanding(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotCardDef def, HotCustomCardId cardId, HotCard card,
        ref HotStepResult result, ref bool __result)
    {
        if (cardId != HotCustomCardId.CrashLanding
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.CrashLandingUpgrade)
            return true;

        int playIndex = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, card.CardUid);
        int damage = def.GetDamage(card.UpgradeLevel, card.Var0Delta);
        HotCombatEngine.ExecuteAllEnemiesAttack(ref s, ref cold, rules, scratch, playIndex, damage, hits: 1, powered: true);

        int maxHand = s.MaxHandSize > 0 ? s.MaxHandSize : 10;
        int count = Math.Max(0, maxHand - s.HandCount);
        ushort collisionCourse = rules.GetCardDefId(HotCustomCardId.CollisionCourse);
        for (int i = 0; i < count && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, collisionCourse, HotPileKind.Hand);

        result = new HotStepResult(Executed: true, NeedsChoice: scratch.NeedsChoice, Outcome: s.TerminalOutcome);
        __result = true;
        return false;
    }
}
