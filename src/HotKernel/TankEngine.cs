using System.Globalization;
using System.Text;
using CombatSolver.HotKernel;
using HextechRunes;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string TankBasePrefix = "HEXTECH_COMPAT_TANK_BASE_";
    private const string TankGrowthPrefix = "HEXTECH_COMPAT_TANK_GROWTH_";

    private static int AddTankEngineState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, HextechMayhemModifier modifier)
    {
        int first = hot.RelicStateCount;
        var tracking = modifier.CombatTracking;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int index = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, TankBasePrefix + i,
                i == 0 ? HotHookMask.BeforeSideTurnStart : HotHookMask.None, 0);
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, TankGrowthPrefix + i, HotHookMask.None, 0);
            if (i >= hot.EnemyCount)
                continue;

            uint id = hot.Enemies[i].Vital.CombatId;
            hot.RelicStates[index] = new HotRelicState
            {
                Current = tracking.MonsterMaxHpCoefficientBase.GetValueOrDefault(id, hot.Enemies[i].Vital.MaxHp),
                PreviousOrAux = unchecked((int)id),
            };
            hot.RelicStates[index + 1] = new HotRelicState
            {
                Current = PackTankProgress(tracking.TankEngineStacks.GetValueOrDefault(id),
                    tracking.TankEngineLastAppliedRound.GetValueOrDefault(id)),
                PreviousOrAux = tracking.MonsterMaxHpCoefficientProjected.GetValueOrDefault(id),
            };
        }
        return first;
    }

    private static int PackTankProgress(int stacks, int round)
        => unchecked((int)(((uint)stacks << 16) | (uint)(ushort)round));

    private static void InitializeSpawnedTankEngine(ref CombatHotState s, int first, int slot, int baseHp, bool projected)
    {
        int index = first + slot * 2;
        ref readonly HotCreature enemy = ref s.Enemies[slot].Vital;
        s.RelicStates[index] = new HotRelicState { Current = baseHp, PreviousOrAux = unchecked((int)enemy.CombatId) };
        s.RelicStates[index + 1] = new HotRelicState { PreviousOrAux = projected ? enemy.MaxHp : 0 };
    }

    private static void ApplyTankEngine(ref CombatHotState s, HotRules rules, CombatEffects effects)
    {
        PowerEffects powers = effects.Powers;
        decimal otherScale = EnemyPersistentMaxHpMultiplier(in s, effects);
        for (int i = 0; i < s.RosterCount; i++)
        {
            int slot = s.ActiveEnemyRoster[i];
            ref HotCreature enemy = ref s.Enemies[slot].Vital;
            if (enemy.CurrentHp <= 0)
                continue;

            int index = powers.TankEngineSlot + slot * 2;
            ref HotRelicState baseline = ref s.RelicStates[index];
            ref HotRelicState growth = ref s.RelicStates[index + 1];
            if (baseline.Current <= 0 || unchecked((uint)baseline.PreviousOrAux) != enemy.CombatId)
                InitializeSpawnedTankEngine(ref s, powers.TankEngineSlot, slot, enemy.MaxHp, projected: false);
            if ((ushort)growth.Current == s.RoundNumber)
                continue;

            int stacks = (int)((uint)growth.Current >> 16) + 1;
            growth.Current = PackTankProgress(stacks, s.RoundNumber);
            if (growth.PreviousOrAux > 0)
                baseline.Current = (int)Math.Clamp((long)baseline.Current + enemy.MaxHp - growth.PreviousOrAux, 1, int.MaxValue);

            int nextMax = (int)Math.Clamp(decimal.Floor(baseline.Current * otherScale * (1m + stacks * 0.05m)), 1m, int.MaxValue);
            int delta = nextMax - enemy.MaxHp;
            enemy.MaxHp = nextMax;
            enemy.CurrentHp = rules.IsFurCoatActiveInCurrentRoom && rules.HasRelic(HotRelicId.FurCoat)
                ? 1 : (int)Math.Min(nextMax, (long)enemy.CurrentHp + Math.Max(0, delta));
            growth.PreviousOrAux = nextMax;
        }
    }

    private static void NormalizeTankEngineContinuation(StringBuilder text)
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
        var baselines = new (uint Id, int Hp)[HotLimits.MaxEnemies];
        var growth = new (int Progress, int Projected)[HotLimits.MaxEnemies];
        List<string> remaining = [];
        foreach (string entry in stamp[start..end].Split(','))
        {
            bool isBase = entry.StartsWith(TankBasePrefix, StringComparison.Ordinal);
            if (!isBase && !entry.StartsWith(TankGrowthPrefix, StringComparison.Ordinal))
            {
                remaining.Add(entry);
                continue;
            }

            string[] fields = entry.Split('/');
            int slot = int.Parse(fields[0].AsSpan(isBase ? TankBasePrefix.Length : TankGrowthPrefix.Length), CultureInfo.InvariantCulture);
            int current = int.Parse(fields[1], CultureInfo.InvariantCulture);
            int aux = int.Parse(fields[2], CultureInfo.InvariantCulture);
            if (isBase)
                baselines[slot] = (unchecked((uint)aux), current);
            else
                growth[slot] = (current, aux);
        }

        text.Remove(start, end - start).Insert(start, string.Join(",", remaining));
        text.Append(";hextech_tank_engine=");
        foreach (int slot in Enumerable.Range(0, baselines.Length)
            .Where(slot => baselines[slot].Hp > 0 && roster.Contains(baselines[slot].Id))
            .OrderBy(slot => baselines[slot].Id))
        {
            text.Append(baselines[slot].Id).Append('/').Append(baselines[slot].Hp).Append('/')
                .Append(growth[slot].Progress).Append('/').Append(growth[slot].Projected).Append(',');
        }
    }
}
