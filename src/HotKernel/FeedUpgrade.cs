using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record FeedEffect(int BaseHp, decimal OtherScale, int[] Stacks, bool[] Active)
    {
        public int BaseSlot { get; set; }
    }

    private static FeedEffect? CaptureFeedUpgrade(Player owner)
    {
        FeedUpgradeRune[] feeds = owner.Relics.OfType<FeedUpgradeRune>().ToArray();
        if (feeds.Length == 0)
            return null;

        decimal otherScale = HextechMaxHpScaling.CombineScales(
            owner.Relics.OfType<IHextechMaxHpScalingRune>().Where(rune => rune is not FeedUpgradeRune).Select(rune => rune.MaxHpScale),
            owner.Relics.OfType<IHextechPercentHpForge>().Select(forge => forge.MaxHpPercentTotal));
        int baseHp = HextechMaxHpScaling.GetPrimary(owner)?.BaseMaxHp ?? 0;
        if (baseHp <= 0)
            baseHp = Math.Max(1, (int)decimal.Floor(owner.Creature.MaxHp / HextechMaxHpScaling.GetScale(owner)));
        return new FeedEffect(baseHp, otherScale, feeds.Select(rune => rune.SavedStacks).ToArray(),
            feeds.Select(rune => !rune.IsMelted).ToArray());
    }

    private static void InstallFeedUpgrade(Harmony harmony)
    {
        var gain = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.GainMaxHp) && method.GetParameters().Length == 6);
        harmony.Patch(gain, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ScaleFeedMaxHpGain)));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.LoseMaxHp), prefix: nameof(ScaleFeedMaxHpLoss));
    }

    private static void AddFeedState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, FeedEffect feed)
    {
        feed.BaseSlot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
            "HEXTECH_COMPAT_FEED_BASE", HotHookMask.AfterCardPlayed, feed.BaseHp);
        for (int i = 0; i < feed.Stacks.Length; i++)
            AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds, $"HEXTECH_COMPAT_FEED_STACKS_{i}",
                HotHookMask.None, feed.Stacks[i]);
    }

    private static int GetFeedMaxHp(in CombatHotState s, FeedEffect feed)
    {
        decimal scale = feed.OtherScale;
        for (int i = 0; i < feed.Stacks.Length; i++)
            scale *= 1m + 0.15m * s.RelicStates[feed.BaseSlot + i + 1].Current;
        return Math.Max(1, (int)decimal.Floor(s.RelicStates[feed.BaseSlot].Current * scale));
    }

    private static void ScaleFeedMaxHpGain(ref CombatHotState s, HotRules rules, byte targetSlot, ref int amount)
        => ScaleFeedMaxHpDelta(ref s, rules, targetSlot, ref amount, 1);

    private static void ScaleFeedMaxHpLoss(ref CombatHotState s, HotRules rules, byte targetSlot, ref int amount)
        => ScaleFeedMaxHpDelta(ref s, rules, targetSlot, ref amount, -1);

    private static void ScaleFeedMaxHpDelta(ref CombatHotState s, HotRules rules, byte targetSlot, ref int amount, int sign)
    {
        if (targetSlot != 0 || amount <= 0 || s.Player.CurrentHp <= 0
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.Feed is not { } feed)
            return;

        ref int baseHp = ref s.RelicStates[feed.BaseSlot].Current;
        baseHp = Math.Max(1, baseHp + sign * amount);
        amount = Math.Max(0, sign * (GetFeedMaxHp(in s, feed) - s.Player.MaxHp));
    }

    private static void ApplyFeedUpgrade(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, in HotHookArgs args, FeedEffect feed)
    {
        int slot = args.TargetSlot - 3;
        if (args.ActorSlot != 0 || s.Player.CurrentHp <= 0 || (uint)slot >= s.EnemyCount
            || s.Enemies[slot].Vital.CurrentHp > 0 || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
            || rules.Cards[args.CardDefId].CardId != HotCustomCardId.Feed || !HotCombatEngine.IsInProgress(in s))
            return;

        for (int i = 0; i < feed.Active.Length && !scratch.NeedsChoice; i++)
        {
            if (!feed.Active[i])
                continue;
            int previous = s.Player.MaxHp;
            s.RelicStates[feed.BaseSlot + i + 1].Current++;
            int maxHp = GetFeedMaxHp(in s, feed);
            s.Player.MaxHp = maxHp;
            if (maxHp > previous)
                HotCombatEngine.HealCreature(ref s, ref cold, rules, scratch, 0, maxHp - previous);
        }
    }
}
