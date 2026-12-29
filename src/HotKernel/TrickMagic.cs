using CombatSolver.HotKernel;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static PowerEffects AddTrickMagicRules(HotRootBuilder.BuilderContext ctx, PowerEffects powers)
    {
        TrickMagicCard card = ModelDb.Card<TrickMagicCard>();
        ctx.EnsureCanonicalCardDef(card);
        ushort replayId = ctx.EnsurePowerDef(ModelDb.Power<HextechAttackReplayPower>());
        HotPowerDef original = ctx.Powers[replayId];
        ctx.Powers[replayId] = new HotPowerDef
        {
            DefId = original.DefId, Entry = original.Entry, Type = original.Type, StackType = original.StackType,
            HookMask = HotHookMask.ModifyCardPlayCount, CanHealPlayer = false, HasRelevantTurnStartAmount = false,
            HasRelevantSkipDurationTick = false, SetupWeight = 0, OrderedVarNames = original.OrderedVarNames,
            DefaultVarValues = original.DefaultVarValues,
        };
        return powers with { TrickMagicEntry = card.Id.Entry, AttackReplayDefId = replayId,
            TrickBufferDefId = ctx.EnsurePowerDef(ModelDb.Power<BufferPower>()) };
    }

    private static bool ExecuteCompatCardEffects(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, int playOffsetInPlay)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            return true;

        HotCard card = s.Cards[s.PlayStart + playOffsetInPlay];
        HotCardDef def = rules.Cards[card.CardDefId];
        PowerEffects powers = effects.Powers;
        if (powers.PactsEndUpgrade != null && def.CardId == HotCustomCardId.PactsEnd)
        {
            HotCombatEngine.ExecuteAllEnemiesAttack(ref s, ref cold, rules, scratch, s.PlayStart + playOffsetInPlay,
                def.GetDamage(card.UpgradeLevel, card.Var0Delta), 1, powered: true);
            return false;
        }
        if (powers.BigKnife && def.CardId == HotCustomCardId.SovereignBlade
            && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.FanOfKnivesPower) > 0)
        {
            HotCombatEngine.ExecuteAllEnemiesAttack(ref s, ref cold, rules, scratch, s.PlayStart + playOffsetInPlay,
                def.GetDamage(card.UpgradeLevel, card.Var0Delta), def.GetHits(card.UpgradeLevel), powered: true);
            return false;
        }
        if (def.Entry == powers.BladeWaltzEntry)
        {
            ExecuteBladeWaltz(ref s, ref cold, rules, scratch, playOffsetInPlay, in card, def);
            return false;
        }
        if (def.Entry == powers.TrickMagicEntry)
        {
            int draw = HotCombatEngine.GetNamedVarInt(in card, def, "Cards", 2);
            HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, draw, fromHandDraw: false);
            if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
            {
                int buffer = HotCombatEngine.GetNamedVarInt(in card, def, "BufferPower", card.UpgradeLevel > 0 ? 2 : 1);
                int replays = HotCombatEngine.GetNamedVarInt(in card, def, "Replays", 1);
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, 0, 0, powers.TrickBufferDefId, buffer, isCardSource: true);
                HotCombatEngine.ApplyPower(ref s, ref cold, rules, scratch, 0, 0, powers.AttackReplayDefId, replays, isCardSource: true);
            }
            return false;
        }
        if (def.CardId != HotCustomCardId.Voltaic || powers.VoltaicSlot < 0)
            return true;

        ReplayVoltaicHistory(ref s, ref cold, rules, scratch, powers.VoltaicSlot);
        return false;
    }
}
