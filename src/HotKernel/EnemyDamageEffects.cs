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
    private const int TormentorCountIncrement = 8;
    private const int TormentorCountMask = 3 * TormentorCountIncrement;
    private const int PorcupineHitIncrement = 32;
    private const int PorcupineHitMask = 3 * PorcupineHitIncrement;
    private const int RepulsorTriggered = 1 << 7;
    private const int MountainPreviousTurn = 1 << 8;
    private const int MountainDamaged = 1 << 9;
    private const int SpeedDemonPending = 1 << 10;
    private const int CourageCountIncrement = 1 << 11;
    private const int CourageCountMask = 3 * CourageCountIncrement;
    private const int DawnTriggered = 1 << 13;
    private const int ClownCollegeTriggered = 1 << 14;
    private const int DevilsDanceTriggered = 1 << 15;
    private const int PorcupineThornsShift = 16;

    private static PowerEffects AddEnemyDamageState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, RootCapture capture, PowerEffects powers)
    {
        bool bloodPact = (capture.Effects.Enemy & EnemyEffects.BloodPact) != 0;
        bool escapePlan = (capture.Effects.Enemy & EnemyEffects.EscapePlan) != 0;
        bool tormentor = (capture.Effects.Enemy & EnemyEffects.Tormentor) != 0;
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
        if (powers.PorcupineThorns > 0)
            ctx.EnsurePowerDef(ModelDb.Power<ThornsPower>());

        if (powers.DawnRegenPercent > 0m)
            ctx.EnsurePowerDef(ModelDb.Power<RegenPower>());
        if (powers.CourageTier > 0)
            ctx.EnsurePowerDef(ModelDb.Power<PlatingPower>());
        if (powers.RepulsorSlippery > 0 || powers.EnemyClownCollege)
            ctx.EnsurePowerDef(ModelDb.Power<SlipperyPower>());

        int start = hot.RelicStateCount;
        var tracking = capture.Modifier!.CombatTracking;
        HotHookMask hooks = HotHookMask.BeforeSideTurnStart;
        if (bloodPact || escapePlan || powers.PorcupineThorns > 0 || powers.RepulsorSlippery > 0 || powers.MountainSoul || powers.DawnRegenPercent > 0m || powers.EnemyClownCollege)
            hooks |= HotHookMask.AfterDamageReceived;
        if (tormentor || powers.CourageTier > 0)
            hooks |= HotHookMask.AfterPowerAmountChanged;
        if (powers.SpeedDemonBlockPercent > 0m || powers.DevilsDanceHealPercent > 0m)
            hooks |= HotHookMask.AfterDamageGiven;
        if (powers.PorcupineThorns > 0)
            hooks |= HotHookMask.BeforeTurnEnd;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                EnemyDamageEntryPrefix + i, i == 0 ? hooks : HotHookMask.None, 0);
            if (i >= hot.EnemyCount)
                continue;
            uint id = hot.Enemies[i].Vital.CombatId;
            hot.RelicStates[slot].PreviousOrAux = unchecked((int)id);
            hot.RelicStates[slot].Current =
                (bloodPact ? tracking.BloodPactProcsThisTurn.GetValueOrDefault(id) : 0)
                | (escapePlan && tracking.EscapePlanTriggered.Contains(id) ? EscapedThreshold : 0)
                | (powers.SpeedDemonBlockPercent > 0m && tracking.SpeedDemonPending.Contains(id) ? SpeedDemonPending : 0)
                | (powers.DevilsDanceHealPercent > 0m && tracking.DevilsDanceTriggeredThisTurn.Contains(id) ? DevilsDanceTriggered : 0)
                | (powers.MountainSoul && tracking.MountainSoulHasPreviousTurn.Contains(id) ? MountainPreviousTurn : 0)
                | (powers.MountainSoul && tracking.MountainSoulDamagedSinceLastTurn.Contains(id) ? MountainDamaged : 0)
                | (powers.RepulsorSlippery > 0 && tracking.RepulsorTriggered.Contains(id) ? RepulsorTriggered : 0)
                | (tormentor ? tracking.TormentorProcsThisTurn.GetValueOrDefault(id) * TormentorCountIncrement : 0)
                | (powers.CourageTier > 0 ? tracking.CourageProcsThisTurn.GetValueOrDefault(id) * CourageCountIncrement : 0)
                | (powers.DawnRegenPercent > 0m && tracking.DawnTriggered.Contains(id) ? DawnTriggered : 0)
                | (powers.EnemyClownCollege && tracking.ClownCollegeProcsThisTurn.GetValueOrDefault(id) > 0 ? ClownCollegeTriggered : 0)
                | (powers.PorcupineThorns > 0
                    ? (tracking.EnemyPorcupineUnblockedHitsThisCombat.GetValueOrDefault(id)
                        % PorcupineEnemyHex.HitsPerTriggerPerPlayer) * PorcupineHitIncrement
                        | (tracking.EnemyPorcupineTemporaryThornsThisTurn.GetValueOrDefault(id) << PorcupineThornsShift)
                    : 0);
        }
        return powers with { EnemyDamageSlot = start, BloodPactDefId = bloodDefId };
    }

    private static void DispatchEnemyDamageEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, HotHookMask hook, in HotHookArgs args, CombatEffects effects)
    {
        int firstSlot = effects.Powers.EnemyDamageSlot;
        bool escapePlan = (effects.Enemy & EnemyEffects.EscapePlan) != 0;
        if (hook == HotHookMask.AfterDamageGiven && effects.Powers.DevilsDanceHealPercent > 0m
            && args.ActorSlot >= 3 && args.TargetSlot < 3 && args.UnblockedDamage > 0
            && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
            && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
            && HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp > 0)
            ApplyDevilsDance(ref s, ref cold, rules, scratch, args.ActorSlot, effects.Powers);
        if (effects.Powers.SpeedDemonBlockPercent > 0m)
        {
            if (hook == HotHookMask.AfterDamageGiven && args.ActorSlot >= 3 && args.TargetSlot < 3
                && args.UnblockedDamage > 0 && HotCombatEngine.IsCreatureSlotValid(in s, args.TargetSlot)
                && HotCombatEngine.IsCreatureSlotValid(in s, args.ActorSlot)
                && HotCombatEngine.GetCreatureRef(ref s, args.TargetSlot).CurrentHp > 0
                && HotCombatEngine.GetCreatureRef(ref s, args.ActorSlot).CurrentHp > 0)
                GetEnemyDamageState(ref s, args.ActorSlot - 3, firstSlot).Current |= SpeedDemonPending;
            if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player)
                ApplySpeedDemonBlock(ref s, ref cold, rules, scratch, firstSlot, effects.Powers.SpeedDemonBlockPercent);
        }
        if (hook == HotHookMask.BeforeSideTurnStart && args.Side == HotCombatSide.Player)
        {
            for (int i = 0; i < HotLimits.MaxEnemies; i++)
                s.RelicStates[firstSlot + i].Current &= ~(BloodPactCountMask | TormentorCountMask | CourageCountMask
                    | ClownCollegeTriggered | DevilsDanceTriggered);
            if (escapePlan)
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                    ApplyEscapePlan(ref s, ref cold, rules, scratch, s.ActiveEnemyRoster[i], firstSlot);
            if (effects.Powers.MountainSoul)
                for (int i = 0; i < s.RosterCount && !scratch.NeedsChoice; i++)
                {
                    byte slot = s.ActiveEnemyRoster[i];
                    ref readonly HotCreature mountainEnemy = ref s.Enemies[slot].Vital;
                    if ((mountainEnemy.Flags & HotCreatureFlags.Alive) == 0)
                        continue;
                    ref HotRelicState mountain = ref GetEnemyDamageState(ref s, slot, firstSlot);
                    if ((mountain.Current & (MountainPreviousTurn | MountainDamaged)) == MountainPreviousTurn)
                        HotCombatEngine.GainBlock(ref s, ref cold, rules, scratch, (byte)(3 + slot),
                            HextechEnemyHexContext.FractionOfMaxHp(mountainEnemy.MaxHp, 0.1m), isCardBlock: false);
                    mountain.Current = (mountain.Current | MountainPreviousTurn) & ~MountainDamaged;
                }
            return;
        }

        int enemySlot = args.TargetSlot - 3;
        if (hook != HotHookMask.AfterDamageReceived || args.UnblockedDamage <= 0
            || (uint)enemySlot >= s.EnemyCount || s.Enemies[enemySlot].Vital.CurrentHp <= 0)
            return;

        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, firstSlot);
        if (effects.Powers.MountainSoul)
            tracking.Current |= MountainDamaged;
        if (effects.Powers.EnemyClownCollege && (tracking.Current & ClownCollegeTriggered) == 0)
        {
            tracking.Current |= ClownCollegeTriggered;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                HotPowerId.SlipperyPower, 1);
        }
        if (effects.Powers.DawnRegenPercent > 0m && (tracking.Current & DawnTriggered) == 0)
        {
            ref readonly HotCreature dawnTarget = ref s.Enemies[enemySlot].Vital;
            if (dawnTarget.CurrentHp * 2L < dawnTarget.MaxHp)
            {
                tracking.Current |= DawnTriggered;
                int regen = HextechEnemyHexContext.FractionOfMaxHp(dawnTarget.MaxHp, effects.Powers.DawnRegenPercent);
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                    HotPowerId.RegenPower, regen);
            }
        }
        ushort blood = effects.Powers.BloodPactDefId;
        if (blood != 0 && (tracking.Current & BloodPactCountMask) < 2)
        {
            tracking.Current++;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                HotPowerId.StrengthPower, 1);
            HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot, blood, 1);
        }
        if (effects.Powers.PorcupineThorns > 0 && !scratch.NeedsChoice)
        {
            if ((tracking.Current & PorcupineHitMask) == PorcupineHitMask)
            {
                tracking.Current &= ~PorcupineHitMask;
                tracking.Current += effects.Powers.PorcupineThorns << PorcupineThornsShift;
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                    HotPowerId.ThornsPower, effects.Powers.PorcupineThorns, isCardSource: args.CardDefId != 0);
            }
            else
                tracking.Current += PorcupineHitIncrement;
        }
        if (escapePlan && !scratch.NeedsChoice)
            ApplyEscapePlan(ref s, ref cold, rules, scratch, enemySlot, firstSlot);

        int slippery = effects.Powers.RepulsorSlippery;
        ref readonly HotCreature enemy = ref s.Enemies[enemySlot].Vital;
        if (slippery > 0 && !scratch.NeedsChoice && enemy.CurrentHp > 0
            && enemy.CurrentHp < enemy.MaxHp * HextechEnemyHexEffect.EnemyHealthThresholdPercent
            && (tracking.Current & RepulsorTriggered) == 0)
        {
            tracking.Current |= RepulsorTriggered;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, args.TargetSlot, args.TargetSlot,
                HotPowerId.SlipperyPower, slippery);
        }
    }

    private static void ApplyDevilsDance(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte dealerSlot, PowerEffects powers)
    {
        int enemySlot = dealerSlot - 3;
        ref readonly HotCreature dealer = ref s.Enemies[enemySlot].Vital;
        if ((dealer.Flags & HotCreatureFlags.Alive) == 0)
            return;

        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, powers.EnemyDamageSlot);
        if ((tracking.Current & DevilsDanceTriggered) != 0)
            return;

        tracking.Current |= DevilsDanceTriggered;
        int heal = HextechEnemyHexContext.FractionOfMaxHp(dealer.MaxHp, powers.DevilsDanceHealPercent);
        HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, dealerSlot, heal);
    }

    private static void RetirePorcupineThorns(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int firstSlot)
    {
        Span<(uint Id, byte Enemy)> pending = stackalloc (uint, byte)[HotLimits.MaxEnemies];
        int count = 0;
        for (byte i = 0; i < s.EnemyCount; i++)
        {
            HotRelicState state = s.RelicStates[firstSlot + i];
            if ((uint)state.Current >> PorcupineThornsShift != 0)
                pending[count++] = (unchecked((uint)state.PreviousOrAux), i);
        }
        pending[..count].Sort();
        foreach (var (id, enemy) in pending[..count])
        {
            ref HotRelicState state = ref s.RelicStates[firstSlot + enemy];
            int thorns = (int)((uint)state.Current >> PorcupineThornsShift);
            state.Current &= (1 << PorcupineThornsShift) - 1;
            if (s.Enemies[enemy].Vital.CombatId == id && HotCombatEngine.IsValidEnemyTarget(in s, enemy))
            {
                byte target = (byte)(3 + enemy);
                HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target, HotPowerId.ThornsPower, -thorns);
            }
            if (scratch.NeedsChoice)
                return;
        }
    }

    private static void ApplyEnemyCourage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte target, PowerEffects powers)
    {
        int enemySlot = target - 3;
        ref HotRelicState tracking = ref GetEnemyDamageState(ref s, enemySlot, powers.EnemyDamageSlot);
        if ((tracking.Current & CourageCountMask) >= 2 * CourageCountIncrement)
            return;

        tracking.Current += CourageCountIncrement;
        int plating = CourageOfColossusEnemyHex.ResolvePlating(s.Enemies[enemySlot].Vital.MaxHp, powers.CourageTier);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, target, target, HotPowerId.PlatingPower, plating);
    }

    private static void ApplySpeedDemonBlock(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int firstSlot, decimal percent)
    {
        Span<(uint Id, byte Slot)> pending = stackalloc (uint, byte)[HotLimits.MaxEnemies];
        int count = 0;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            ref HotRelicState tracking = ref GetEnemyDamageState(ref s, slot, firstSlot);
            if ((tracking.Current & SpeedDemonPending) == 0)
                continue;
            tracking.Current &= ~SpeedDemonPending;
            if (s.Enemies[slot].Vital.CurrentHp > 0)
                pending[count++] = (s.Enemies[slot].Vital.CombatId, slot);
        }
        pending[..count].Sort();
        for (int i = 0; i < count && !scratch.NeedsChoice; i++)
        {
            byte slot = pending[i].Slot;
            int block = HextechEnemyHexContext.FractionOfMaxHp(s.Enemies[slot].Vital.MaxHp, percent);
            HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch, (byte)(3 + slot),
                block, isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
        }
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

    private static void NormalizeEnemyRosterCounters(StringBuilder text, string entryPrefix, string stampField)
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
            if (!entry.StartsWith(entryPrefix, StringComparison.Ordinal))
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
        text.Append(stampField);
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
