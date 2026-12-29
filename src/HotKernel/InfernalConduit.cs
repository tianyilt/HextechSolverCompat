using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void ApplyInfernalConduit(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook is not (HotHookMask.AfterDamageGiven or HotHookMask.BeforeTurnEnd or HotHookMask.AfterPlayerTurnStartEarly)
            || scratch.NeedsChoice || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.InfernalConduitEntry is not { } entry)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != entry)
            return;

        ref int pending = ref s.RelicStates[relic.StateSlot].Current;
        ushort burnDefId = effects.Powers.BurnDefId;
        if (hook == HotHookMask.AfterPlayerTurnStartEarly)
        {
            if (args.ActorSlot != 0 || pending <= 0)
                return;
            int energy = pending;
            pending = 0;
            HotCombatEngine.GainEnergy(ref s, rules, energy);
        }
        else if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player)
        {
            pending = 0;
            for (int i = 0; i < s.RosterCount; i++)
            {
                byte enemy = s.ActiveEnemyRoster[i];
                if ((s.Enemies[enemy].Vital.Flags & HotCreatureFlags.Alive) == 0)
                    continue;
                int power = HotCombatEngine.FindPowerIndex(in s, (byte)(3 + enemy), burnDefId);
                if (power >= 0)
                    pending += Math.Max(0, (int)s.Powers[power].Amount) / 5;
            }
        }
        else if (hook == HotHookMask.AfterDamageGiven && args.TargetSlot >= 3
            && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot))
        {
            bool hasCard = args.CardDefId > 0 && args.CardDefId < rules.Cards.Length;
            bool originalSkill = hasCard && rules.Cards[rules.Cards[args.CardDefId].CanonicalDefId].Type == CardType.Skill;
            if ((args.ActorSlot < 3 || hasCard) && (args.IsPoweredAttack || originalSkill))
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, 0,
                    burnDefId, 2, isCardSource: hasCard);
        }
    }
}
