using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record EarthAwakensEffect(string Entry, int DrawThreshold, int Damage, int Increment);

    private static EarthAwakensEffect? CaptureEarthAwakens(EarthAwakensRune? rune)
    {
        if (rune is not { IsMelted: false })
            return null;

        int threshold = rune.DynamicVars["CardsNeeded"].IntValue;
        if (threshold <= 0)
            throw Unsupported("Earth Awakens requires a positive draw threshold");
        return new(rune.Id.Entry, threshold, rune.DynamicVars["RollingBoulderPower"].IntValue,
            ModelDb.Power<RollingBoulderPower>().DynamicVars.Damage.IntValue);
    }

    private static void DefineEarthAwakens(HotRootBuilder.BuilderContext ctx, EarthAwakensEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Earth Awakens definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterCardDrawn, true);
        ctx.EnsurePowerDef(ModelDb.Power<RollingBoulderPower>());
    }

    private static void ApplyEarthAwakensDraw(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, byte activeRelicIdx)
    {
        if (s.Player.CurrentHp <= 0 || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.EarthAwakens is not { } effect)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != effect.Entry)
            return;

        if (++s.RelicStates[relic.StateSlot].Current % effect.DrawThreshold != 0)
            return;

        ushort defId = rules.GetPowerDefId(HotPowerId.RollingBoulderPower);
        if (HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, 0, 0,
                HotPowerId.RollingBoulderPower, effect.Damage) <= 0)
            return;

        for (int i = s.PowerCount - 1; i >= 0; i--)
        {
            if (s.Powers[i].OwnerSlot != 0 || s.Powers[i].PowerDefId != defId)
                continue;

            s.Powers[i].Aux0 = effect.Increment;
            break;
        }
    }

    private static bool ApplyEarthAwakensRoll(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int powerIdx, ushort defId)
    {
        if (s.Powers[powerIdx].OwnerSlot != 0 || s.CurrentSide != HotCombatSide.Player
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.EarthAwakens is not { } effect)
            return false;

        Span<int> amounts = stackalloc int[HotLimits.MaxPowers];
        int count = 0;
        int first = -1;
        for (int i = 0; i < s.PowerCount; i++)
        {
            if (s.Powers[i].OwnerSlot != 0 || s.Powers[i].PowerDefId != defId)
                continue;

            if (count == 0)
                first = i;
            amounts[count++] = s.Powers[i].Amount;
        }

        if (count < 2)
            return false;
        if (powerIdx != first)
            return true;

        Span<byte> enemies = stackalloc byte[HotLimits.MaxEnemies];
        int enemyCount = HotCombatEngine.SnapshotLivingEnemies(in s, enemies);
        for (int enemy = 0; enemy < enemyCount && !scratch.NeedsChoice; enemy++)
        {
            byte target = (byte)(enemies[enemy] + 3);
            for (int boulder = 0; boulder < count && !scratch.NeedsChoice; boulder++)
                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0,
                    target, amounts[boulder], isPoweredAttack: false);
        }

        for (byte boulder = 0; boulder < count; boulder++)
        {
            int index = HotCombatEngine.FindPowerOccurrenceIndex(in s, 0, defId, boulder);
            if (index >= 0)
                s.Powers[index].Amount += s.Powers[index].Aux0 > 0 ? s.Powers[index].Aux0 : effect.Increment;
        }

        return true;
    }
}
