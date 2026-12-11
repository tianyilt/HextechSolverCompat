using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static PowerEffects DefineOwlAndGlobeHeadPowers(HotRootBuilder.BuilderContext ctx, PowerEffects powers)
    {
        if (powers.EnemyOwl)
        {
            ushort id = ctx.EnsurePowerDef(ModelDb.Power<HextechSoarPower>());
            SetOpeningPowerHooks(ctx, id, HotHookMask.AfterTurnEnd | HotHookMask.ModifyDamageMultiplicative);
            powers = powers with { HextechSoarDefId = id };
        }

        if (powers.EnemyGlobeHead || powers.EnemySolidTimeAmount > 0)
        {
            ushort id = ctx.EnsurePowerDef(ModelDb.Power<HextechGalvanicPower>());
            SetOpeningPowerHooks(ctx, id, HotHookMask.AfterCardEnteredCombat | HotHookMask.AfterCardPlayed);
            ctx.EnsureAfflictionDef(ModelDb.Affliction<Galvanized>());
            powers = powers with { HextechGalvanicDefId = id };
        }
        return powers;
    }

    private static void SetOpeningPowerHooks(HotRootBuilder.BuilderContext ctx, ushort id, HotHookMask hooks)
    {
        HotPowerDef original = ctx.Powers[id];
        ctx.Powers[id] = new HotPowerDef
        {
            DefId = id, Entry = original.Entry, Type = original.Type, StackType = original.StackType,
            HookMask = hooks, CanHealPlayer = false, HasRelevantTurnStartAmount = false,
            HasRelevantSkipDurationTick = false, SetupWeight = 0, OrderedVarNames = original.OrderedVarNames,
            DefaultVarValues = original.DefaultVarValues,
        };
    }

    private static bool DispatchOwlAndGlobeHeadPower(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, int powerIdx, HotPowerDef def, ref HotHookArgs args)
    {
        if (def.PowerId != HotPowerId.None || def.DefId == 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return false;

        HotPower power = s.Powers[powerIdx];
        if (def.DefId == effects.Powers.HextechSoarDefId)
        {
            if (power.Amount > 0 && hook == HotHookMask.ModifyDamageMultiplicative
                && args.IsPoweredAttack && args.TargetSlot == power.OwnerSlot)
                args.DecimalMultiplier *= 0.5m;
            if (power.Amount > 0 && hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Enemy)
                HotCombatEngine.DecrementPowerAt(ref s, rules, powerIdx);
            return true;
        }

        if (def.DefId != effects.Powers.HextechGalvanicDefId)
            return false;
        if (power.OwnerSlot != 0 || power.Amount <= 0 || (uint)args.CardIdx >= (uint)s.TotalCardCount)
            return true;

        byte galvanized = rules.GetAfflictionDefId(HotAfflictionId.Galvanized);
        ref HotCard card = ref s.Cards[args.CardIdx];
        if (hook == HotHookMask.AfterCardEnteredCombat && card.AfflId == 0
            && rules.Cards[card.CardDefId].Type == CardType.Power)
        {
            card.AfflId = galvanized;
            card.AfflAmt = (short)Math.Min(power.Amount, short.MaxValue);
        }
        else if (hook == HotHookMask.AfterCardPlayed && galvanized != 0 && card.AfflId == galvanized)
        {
            HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, 0xFF, 0, power.Amount, isPoweredAttack: false);
        }
        return true;
    }
}
