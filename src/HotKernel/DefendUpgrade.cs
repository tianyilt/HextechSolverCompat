using CombatSolver;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static readonly Action<HotCardDef, int> SetDefendMaxUpgradeLevel =
        AccessTools.PropertySetter(typeof(HotCardDef), nameof(HotCardDef.MaxUpgradeLevel))
            .CreateDelegate<Action<HotCardDef, int>>();

    private static void InstallDefendUpgrade(Harmony harmony)
    {
        Patch(harmony, typeof(SolverUiModelNames), nameof(SolverUiModelNames.Card),
            prefix: nameof(FormatMultiUpgradedDefendTitle));
        Patch(harmony, typeof(HotRootBuilder.BuilderContext), nameof(HotRootBuilder.BuilderContext.EnsureCardDefForLiveInstance),
            prefix: nameof(EnableCanonicalDefendUpgrades));
        Patch(harmony, typeof(HotMonsters), "ApplyDampen",
            prefix: nameof(CaptureDampenEntries), postfix: nameof(RemoveDampenedDefendBlock));
        var upgrade = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.UpgradeCard) && method.GetParameters().Length == 4);
        harmony.Patch(upgrade, postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(AddDefendUpgradeBlock)));
    }

    private static bool FormatMultiUpgradedDefendTitle(string id, int upgrade, ref string __result)
    {
        if (upgrade <= 1 || ModelDb.AllCards.FirstOrDefault(card => card.Id.Entry == id) is not { } canonical
            || (!DefendUpgradeRune.IsBasicDefend(canonical) && !StrikeUpgradeRune.IsBasicStrike(canonical)))
            return true;

        __result = $"{canonical.Title}+{upgrade}";
        return false;
    }

    private static void EnableCanonicalDefendUpgrades(HotRootBuilder.BuilderContext __instance, CardModel liveCard)
    {
        if (_capture?.Effects.Powers is { } powers
            && ((powers.DefendUpgrade && DefendUpgradeRune.IsBasicDefend(liveCard))
                || (powers.StrikeUpgrade && StrikeUpgradeRune.IsBasicStrike(liveCard))))
            SetDefendMaxUpgradeLevel(__instance.Cards[__instance.EnsureCanonicalCardDef(liveCard)], byte.MaxValue);
    }

    private static void CaptureDampenEntries(HotColdSidecar? cold, out int __state)
        => __state = cold?.DampenEntries?.Length ?? 0;

    private static void RemoveDampenedDefendBlock(ref CombatHotState s, HotColdSidecar? cold, HotRules rules, int __state)
    {
        if (cold?.DampenEntries is not { } entries
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (!effects.Powers.DefendUpgrade && !effects.Powers.StrikeUpgrade))
            return;

        for (int i = __state; i < entries.Length; i++)
        {
            HotDampenEntry entry = entries[i];
            if (entry.OriginalUpgrade <= 1)
                continue;
            int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, entry.CardUid);
            if (index < 0)
                continue;
            ref HotCard card = ref s.Cards[index];
            HotCardDef def = rules.Cards[card.CardDefId];
            short extra = (short)(3 * (entry.OriginalUpgrade - 1));
            if (effects.Powers.DefendUpgrade && IsUpgradeableBasicDefend(def))
                card.Var1Delta -= extra;
            if (effects.Powers.StrikeUpgrade && IsUpgradeableBasicStrike(def))
                card.Var0Delta -= extra;
        }
    }

    private static void EnableStarterUpgrades(HotRootBuilder.BuilderContext ctx, PowerEffects powers)
    {
        foreach (HotCardDef def in ctx.Cards)
            if ((powers.DefendUpgrade && IsUpgradeableBasicDefend(def))
                || (powers.StrikeUpgrade && IsUpgradeableBasicStrike(def)))
                SetDefendMaxUpgradeLevel(def, byte.MaxValue);
    }

    private static bool IsUpgradeableBasicDefend(HotCardDef def)
        => def.Rarity == CardRarity.Basic && def.IsDefendTag;

    private static bool IsUpgradeableBasicStrike(HotCardDef def)
        => def.Rarity == CardRarity.Basic && def.IsStrikeTag;

    private static void AddDefendUpgradeBlock(ref CombatHotState s, HotRules rules, int cardIdx, bool __result)
    {
        if (!__result || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || (!effects.Powers.DefendUpgrade && !effects.Powers.StrikeUpgrade))
            return;

        ref HotCard card = ref s.Cards[cardIdx];
        if (card.UpgradeLevel <= 1)
            return;
        HotCardDef def = rules.Cards[card.CardDefId];
        if (effects.Powers.DefendUpgrade && IsUpgradeableBasicDefend(def))
            card.Var1Delta += 3;
        if (effects.Powers.StrikeUpgrade && IsUpgradeableBasicStrike(def))
            card.Var0Delta += 3;
    }
}
