using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static PowerEffects DefineEnemyMasterOfDuality(HotRootBuilder.BuilderContext ctx, PowerEffects powers)
    {
        ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        ctx.EnsurePowerDef(ModelDb.Power<DexterityPower>());
        return powers with
        {
            DualityStrengthLoss = DefineDualityLoss(ctx, ModelDb.Power<HextechTemporaryStrengthLossPower>()),
            DualityDexterityLoss = DefineDualityLoss(ctx, ModelDb.Power<HextechTemporaryDexterityLossPower>()),
        };
    }

    private static ushort DefineDualityLoss(HotRootBuilder.BuilderContext ctx, PowerModel power)
    {
        ushort id = ctx.EnsurePowerDef(power);
        HotPowerDef original = ctx.Powers[id];
        ctx.Powers[id] = new HotPowerDef
        {
            DefId = id, Entry = original.Entry, Type = original.Type, StackType = original.StackType,
            HookMask = HotHookMask.AfterTurnEnd, CanHealPlayer = false, HasRelevantTurnStartAmount = false,
            HasRelevantSkipDurationTick = false, SetupWeight = 0, OrderedVarNames = original.OrderedVarNames,
            DefaultVarValues = original.DefaultVarValues,
        };
        return id;
    }

    private static void ApplyEnemyDualityLoss(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, in HotHookArgs args, PowerEffects powers)
    {
        if (args.ActorSlot != 0 || args.CardDefId == 0 || s.Player.CurrentHp <= 0 || scratch.NeedsChoice)
            return;

        HotCardDef card = rules.Cards[args.CardDefId];
        if (rules.Cards[card.CanonicalDefId].Type == CardType.Skill)
            ApplyDualityLoss(ref s, ref cold, rules, scratch, powers.DualityStrengthLoss, HotPowerId.StrengthPower);
        if (card.Type == CardType.Attack && !scratch.NeedsChoice)
            ApplyDualityLoss(ref s, ref cold, rules, scratch, powers.DualityDexterityLoss, HotPowerId.DexterityPower);
    }

    private static void ApplyDualityLoss(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, ushort lossDefId, HotPowerId stat)
    {
        int amount = HotCombatEngine.TryResolvePowerPreHooksAndArtifact(ref s, ref cold, rules, scratch,
            0, 0, lossDefId, rules.Powers[lossDefId], HotPowerId.None, 1, isCardSource: true);
        if (amount <= 0)
            return;

        HotCombatEngine.ApplyPowerRaw(ref s, ref cold, rules, scratch,
            0, 0, rules.GetPowerDefId(stat), -amount, isCardSource: false);
        HotCombatEngine.ApplyPowerRaw(ref s, ref cold, rules, scratch,
            0, 0, lossDefId, amount, isCardSource: false, skipPreHooksAndArtifact: true);
    }

    private static bool RetireEnemyDualityLoss(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, int powerIdx, HotPowerDef def, in HotHookArgs args)
    {
        if (hook != HotHookMask.AfterTurnEnd || args.Side != HotCombatSide.Player || def.DefId == 0
            || s.Powers[powerIdx].OwnerSlot != 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return false;

        HotPowerId stat = def.DefId == effects.Powers.DualityStrengthLoss ? HotPowerId.StrengthPower
            : def.DefId == effects.Powers.DualityDexterityLoss ? HotPowerId.DexterityPower : HotPowerId.None;
        if (stat == HotPowerId.None)
            return false;

        HotCombatEngine.RetireTempStat(ref s, ref cold, rules, scratch, powerIdx, 0, stat, s.Powers[powerIdx].Amount);
        return true;
    }
}
