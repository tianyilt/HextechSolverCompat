using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static HashSet<byte>? _dischargingMyriadSwords;

    private static void DischargeMyriadSwords(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx)
    {
        if (scratch.NeedsChoice || s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.MyriadSwordsEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry
            || !(_dischargingMyriadSwords ??= []).Add(activeRelicIdx))
            return;

        try
        {
            Span<ushort> blades = stackalloc ushort[HotLimits.MaxCards];
            int count = 0;
            for (int i = s.ExhaustStart; i < s.ExhaustStart + s.ExhaustCount; i++)
                if (rules.Cards[s.Cards[i].CardDefId].CardId == HotCustomCardId.SovereignBlade)
                    blades[count++] = HotCombatEngine.EnsureCardUid(ref s, i);

            for (int i = 0; i < count && !scratch.NeedsChoice && s.Player.CurrentHp > 0
                && !HotCombatEngine.IsOverOrEnding(in s); i++)
            {
                ushort uid = blades[i];
                int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
                if (index < 0)
                    continue;

                ref HotCard blade = ref s.Cards[index];
                int target = -1;
                if (HotCombatEngine.GetEffectiveCardTargetType(in s, in blade, rules.Cards[blade.CardDefId], rules) == TargetType.AnyEnemy)
                {
                    uint best = uint.MaxValue;
                    for (int r = 0; r < s.RosterCount; r++)
                    {
                        byte enemy = s.ActiveEnemyRoster[r];
                        uint id = s.Enemies[enemy].Vital.CombatId;
                        if (HotCombatEngine.IsValidEnemyTarget(in s, enemy) && (target < 0 || id < best))
                        {
                            target = enemy;
                            best = id;
                        }
                    }

                    if (target < 0)
                        break;
                }

                HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, index, target, skipXCapture: true);
                int playIndex = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uid);
                if (playIndex >= 0 && !scratch.NeedsChoice)
                    HotPiles.MoveCard(ref s, playIndex, HotPileKind.Exhaust, s.ExhaustCount);
            }
        }
        finally
        {
            _dischargingMyriadSwords.Remove(activeRelicIdx);
        }
    }
}
