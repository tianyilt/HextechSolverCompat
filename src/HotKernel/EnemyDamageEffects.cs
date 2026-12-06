using System.Globalization;
using System.Text;
using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string EnemyDamageEntryPrefix = "HEXTECH_COMPAT_ENEMY_DAMAGE_";
    private const int EscapedThreshold = 4;
    private const int BloodPactCountMask = 3;

    private static PowerEffects AddEnemyDamageState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, RootCapture capture, PowerEffects powers)
    {
        bool bloodPact = (capture.Effects.Enemy & EnemyEffects.BloodPact) != 0;
        bool escapePlan = (capture.Effects.Enemy & EnemyEffects.EscapePlan) != 0;
        ushort bloodDefId = 0;
        if (bloodPact)
        {
            ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
            bloodDefId = ctx.EnsurePowerDef(ModelDb.Power<HextechBloodPactTemporaryStrengthPower>());
            HotPowerDef original = ctx.Powers[bloodDefId];
            ctx.Powers[bloodDefId] = new HotPowerDef
            {
                DefId = original.DefId, Entry = original.Entry, Type = original.Type, StackType = original.StackType,
                HookMask = HotHookMask.AfterTurnEnd, CanHealPlayer = false, HasRelevantTurnStartAmount = false,
                HasRelevantSkipDurationTick = false, SetupWeight = 0, OrderedVarNames = original.OrderedVarNames,
                DefaultVarValues = original.DefaultVarValues,
            };
        }
        if (escapePlan)
            ctx.EnsurePowerDef(ModelDb.Power<ShrinkPower>());

        int start = hot.RelicStateCount;
        var tracking = capture.Modifier!.CombatTracking;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                EnemyDamageEntryPrefix + i, i == 0 ? HotHookMask.BeforeSideTurnStart | HotHookMask.AfterDamageReceived : HotHookMask.None, 0);
            if (i >= hot.EnemyCount)
                continue;
            uint id = hot.Enemies[i].Vital.CombatId;
            hot.RelicStates[slot].PreviousOrAux = unchecked((int)id);
            hot.RelicStates[slot].Current =
                (bloodPact ? tracking.BloodPactProcsThisTurn.GetValueOrDefault(id) : 0)
                | (escapePlan && tracking.EscapePlanTriggered.Contains(id) ? EscapedThreshold : 0);
        }
        return powers with { EnemyDamageSlot = start, BloodPactDefId = bloodDefId };
    }

    private static void DispatchEnemyDamageEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, in HotHookArgs args, CombatEffects effects)
    {
        int firstSlot = effects.Powers.EnemyDamageSlot;
        bool escapePlan = (effects.Enemy & EnemyEffects.EscapePlan) != 0;
        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player)
        {
            for (int i = 0; i < HotLimits.MaxEnemies; i++)
                s.RelicStates[firstSlot + i].Current &= ~BloodPactCountMask;
            if (escapePlan)
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                    ApplyEscapePlan(ref s, ref cold, rules, scratch, s.ActiveEnemyRoster[i], firstSlot);
            return;
        }

        int enemySlot = args.TargetSlot - 3;
        if (hook != HotHookMask.AfterDamageReceived || args.UnblockedDamage <= 0
            || (uint)enemySlot >= s.EnemyCount || s.Enemies[enemySlot].Vital.CurrentHp <= 0)
            return;

        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, firstSlot);
        ushort blood = effects.Powers.BloodPactDefId;
        if (blood != 0 && (tracking.Current & BloodPactCountMask) < 2)
        {
            tracking.Current++;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                HotPowerId.StrengthPower, 1);
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot, blood, 1);
        }
        if (escapePlan && !scratch.NeedsChoice)
            ApplyEscapePlan(ref s, ref cold, rules, scratch, enemySlot, firstSlot);
    }

    private static ref HotRelicState GetEnemyDamageState(ref CombatHotState s, int enemySlot, int firstSlot)
    {
        ref HotRelicState tracking = ref s.RelicStates[firstSlot + enemySlot];
        int id = unchecked((int)s.Enemies[enemySlot].Vital.CombatId);
        if (tracking.PreviousOrAux != id)
            tracking = new HotRelicState { PreviousOrAux = id };
        return ref tracking;
    }

    private static void ApplyEscapePlan(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int enemySlot, int firstSlot)
    {
        ref HotCreature enemy = ref s.Enemies[enemySlot].Vital;
        if (enemy.CurrentHp <= 0 || enemy.CurrentHp * 2L >= enemy.MaxHp)
            return;
        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, firstSlot);
        if ((tracking.Current & EscapedThreshold) != 0)
            return;
        tracking.Current |= EscapedThreshold;
        byte owner = (byte)(3 + enemySlot);
        HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, owner, (int)(enemy.MaxHp * 3L / 5), isCardBlock: false);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, owner, owner, HotPowerId.ShrinkPower, 1);
    }

    private static void NormalizeEnemyDamageContinuation(StringBuilder text)
    {
        const string field = ";relicCounters=";
        string stamp = text.ToString();
        int start = stamp.IndexOf(field, StringComparison.Ordinal);
        if (start < 0)
            return;
        start += field.Length;
        int end = stamp.IndexOf(';', start);
        if (end < 0)
            end = stamp.Length;

        HashSet<uint> roster = ReadContinuationEnemyRoster(stamp);
        List<string> relics = [];
        SortedDictionary<uint, int> counters = new();
        foreach (string entry in stamp[start..end].Split(','))
        {
            if (!entry.StartsWith(EnemyDamageEntryPrefix, StringComparison.Ordinal))
            {
                relics.Add(entry);
                continue;
            }
            string[] parts = entry.Split('/');
            int count = int.Parse(parts[1], CultureInfo.InvariantCulture);
            uint id = unchecked((uint)int.Parse(parts[2], CultureInfo.InvariantCulture));
            if (count != 0 && roster.Contains(id))
                counters[id] = count;
        }
        text.Remove(start, end - start).Insert(start, string.Join(",", relics));
        text.Append(";hextech_enemy_damage=");
        foreach ((uint id, int count) in counters)
            text.Append(id).Append('/').Append(count).Append(',');
    }

    private static HashSet<uint> ReadContinuationEnemyRoster(string stamp)
    {
        HashSet<uint> roster = [];
        foreach (string part in stamp.Split(';'))
        {
            if (part.Length < 4 || part[0] != 'E' || !char.IsAsciiDigit(part[1]))
                continue;
            int equals = part.IndexOf('=');
            int slash = part.IndexOf('/');
            if (equals >= 0 && slash > equals && uint.TryParse(part.AsSpan(equals + 1, slash - equals - 1), out uint id))
                roster.Add(id);
        }
        return roster;
    }
}
