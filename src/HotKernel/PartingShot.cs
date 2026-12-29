using System.Text;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string PartingShotEntry = "HEXTECH_COMPAT_PARTING_SHOT_";
    private const int InFlightArrowOffset = HotLimits.MaxArrows - 1;
    private sealed record PartingShotEffect(int[]? Damage, bool TwineFirst, int Slot = -1);

    private delegate int PopImpaledArrow(ref HotPower power);
    private static readonly PopImpaledArrow PopPartingShotArrow =
        AccessTools.DeclaredMethod(typeof(HotFoolTarot), "PopFirstArrowFromImpaled").CreateDelegate<PopImpaledArrow>();
    private static readonly AccessTools.FieldRef<bool> IsArrowAttack =
        AccessTools.StaticFieldRefAccess<bool>(AccessTools.DeclaredField(typeof(HotFoolTarot), "t_isArrowAttackActive"));

    private static void InstallPartingShot(Harmony harmony)
    {
        Patch(harmony, typeof(HotFoolTarot), "ShootArrowRaw", postfix: nameof(BeginPartingShot));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.DispatchHooks),
            prefix: nameof(RecordPartingShotHit));
        Patch(harmony, typeof(HotFoolTarot), "ImpaleArrow", prefix: nameof(StorePartingShotHit));
        Patch(harmony, typeof(HotFoolTarot), "DislodgeFirstArrowFromPower", prefix: nameof(DislodgePartingShotArrow));
    }

    private static PartingShotEffect CapturePartingShot(Player owner, PartingShotRune rune)
    {
        var recorded = (Dictionary<ArrowSlot, (Creature Target, int Damage)>)AccessTools.DeclaredField(
            typeof(PartingShotRune), "_impaleDamageByArrow").GetValue(rune)!;
        IReadOnlyList<ArrowSlot> arrows = owner.PlayerCombatState!.Arrows;
        var damage = new int[arrows.Count];
        for (int i = 0; i < damage.Length; i++)
        {
            if (recorded.TryGetValue(arrows[i], out var hit) && !hit.Target.IsDead
                && hit.Target.GetPower<MegaCrit.Sts2.Core.Models.Powers.ImpaledPower>() is { } power
                && power.Arrows.Contains(arrows[i]))
                damage[i] = hit.Damage;
        }

        bool twineFirst = owner.Relics.TakeWhile(relic => relic != rune).Any(relic => relic is Twine && !relic.IsMelted);
        return new PartingShotEffect(damage, twineFirst);
    }

    private static int AddPartingShotState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, int[] damage)
    {
        int first = hot.RelicStateCount;
        for (int i = 0; i < HotLimits.MaxArrows; i++)
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, PartingShotEntry + i,
                i == 0 ? HotHookMask.AfterDamageGiven : HotHookMask.None, i < damage.Length ? damage[i] : 0);
        return first;
    }

    private static void BeginPartingShot(ref CombatHotState s, HotRules rules, int __result)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PartingShot is not { Slot: >= 0 } parting)
            return;

        ClearPartingShotFlight(ref s, parting.Slot);
        s.RelicStates[parting.Slot + InFlightArrowOffset].PreviousOrAux = __result + 1;
    }

    private static void RecordPartingShotHit(ref CombatHotState s, HotRules rules, HotHookMask hook, ref HotHookArgs args)
    {
        if (hook != HotHookMask.AfterDamageGiven || args.ActorSlot != 0 || !args.IsPoweredAttack
            || args.TargetSlot < 3 || !IsArrowAttack()
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PartingShot is not { Slot: >= 0 } parting)
            return;

        if (s.RelicStates[parting.Slot + InFlightArrowOffset].PreviousOrAux != 0)
            s.RelicStates[parting.Slot + args.TargetSlot - 3].PreviousOrAux += args.Amount;
    }

    private static void StorePartingShotHit(ref CombatHotState s, HotRules rules, int targetEnemySlot, int arrowIdx)
    {
        if ((uint)arrowIdx >= s.ArrowCount || (uint)targetEnemySlot >= s.EnemyCount
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PartingShot is not { Slot: >= 0 } parting
            || s.RelicStates[parting.Slot + InFlightArrowOffset].PreviousOrAux != arrowIdx + 1)
            return;

        ref readonly HotCreature target = ref s.Enemies[targetEnemySlot].Vital;
        s.RelicStates[parting.Slot + arrowIdx].Current =
            (target.Flags & HotCreatureFlags.Alive) != 0 && !HotCombatEngine.IsOverOrEnding(in s)
                ? s.RelicStates[parting.Slot + targetEnemySlot].PreviousOrAux : 0;
        ClearPartingShotFlight(ref s, parting.Slot);
    }

    private static void ClearPartingShotFlight(ref CombatHotState s, int first)
    {
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
            s.RelicStates[first + i].PreviousOrAux = 0;
        s.RelicStates[first + InFlightArrowOffset].PreviousOrAux = 0;
    }

    private static bool DislodgePartingShotArrow(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int powerIdx, ushort sourceCardDefId, byte sourceUpgradeLevel)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.PartingShot is not { Slot: >= 0 } parting || (uint)powerIdx >= s.PowerCount)
            return true;

        byte target = s.Powers[powerIdx].OwnerSlot;
        ushort impaled = s.Powers[powerIdx].PowerDefId;
        int arrow = PopPartingShotArrow(ref s.Powers[powerIdx]);
        if ((uint)arrow < s.ArrowCount)
        {
            int damage = s.RelicStates[parting.Slot + arrow].Current;
            s.RelicStates[parting.Slot + arrow].Current = 0;
            // The arrow stays Away during callbacks but no longer belongs to the target's impale list.
            // A death during the bonus hit must not pick it up again in the orphan-arrow sweep.
            s.Fool.Arrows[arrow] &= HotFoolState.ArrowStatusMask;

            int yah = HotCombatEngine.FindPowerIndex(in s, 0, rules.GetPowerDefId(HotPowerId.YahPower));
            if (yah >= 0 && s.Powers[yah].Amount > 0 && (s.Powers[yah].Flags & HotPowerFlags.BoolAux) == 0)
            {
                s.Powers[yah].Flags |= HotPowerFlags.BoolAux;
                HotCombatEngine.GainEnergy(ref s, rules, s.Powers[yah].Amount);
            }

            if (parting.TwineFirst)
                HotRelics.OnArrowDislodged(ref s, ref cold, rules, scratch);
            if (!scratch.NeedsChoice && damage > 0 && s.Player.CurrentHp > 0
                && HotCombatEngine.GetCreatureRef(ref s, target).CurrentHp > 0)
                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0, target, damage, isPoweredAttack: false);
            if (!scratch.NeedsChoice && !parting.TwineFirst)
                HotRelics.OnArrowDislodged(ref s, ref cold, rules, scratch);
            if (scratch.NeedsChoice)
                return false;

            if (sourceCardDefId > 0 && sourceCardDefId < rules.Cards.Length
                && rules.Cards[sourceCardDefId].CardId == HotCustomCardId.EpicRetrieval)
                HotCombatEngine.GainEnergy(ref s, rules, Math.Max(1, rules.Cards[sourceCardDefId].GetMagic(sourceUpgradeLevel)));

            s.Fool.Arrows[arrow] = (ushort)ArrowStatus.Retrieved;
        }

        int current = HotCombatEngine.FindPowerIndex(in s, target, impaled);
        if (current >= 0 && (s.Powers[current].Aux1 >> 25 & 7) == 0)
        {
            HotCombatEngine.RemovePowerAt(ref s, current);
            s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
        }
        return false;
    }

    private static void NormalizePartingShotFlight(StringBuilder text)
    {
        // Continuations compare completed actions. A shot that skipped impaling may leave
        // transient damage in the flight accumulator, which the next shot replaces.
        string stamp = text.ToString();
        int index = stamp.IndexOf(PartingShotEntry, StringComparison.Ordinal);
        while (index >= 0)
        {
            int damage = stamp.IndexOf('/', index) + 1;
            int aux = stamp.IndexOf('/', damage) + 1;
            int end = stamp.IndexOfAny([',', ';'], aux);
            if (end == aux + 1 && stamp[aux] == '0')
            {
                index = stamp.IndexOf(PartingShotEntry, end, StringComparison.Ordinal);
                continue;
            }
            text.Remove(aux, end - aux).Insert(aux, '0');
            stamp = text.ToString();
            index = stamp.IndexOf(PartingShotEntry, aux + 1, StringComparison.Ordinal);
        }
    }
}
