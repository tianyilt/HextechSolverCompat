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
            || !DefendUpgradeRune.IsBasicDefend(canonical))
            return true;

        __result = $"{canonical.Title}+{upgrade}";
        return false;
    }

    private static void EnableCanonicalDefendUpgrades(HotRootBuilder.BuilderContext __instance, CardModel liveCard)
    {
        if (_capture?.Effects.Powers.DefendUpgrade == true && DefendUpgradeRune.IsBasicDefend(liveCard))
            SetDefendMaxUpgradeLevel(__instance.Cards[__instance.EnsureCanonicalCardDef(liveCard)], byte.MaxValue);
    }

    private static void CaptureDampenEntries(HotColdSidecar? cold, out int __state)
        => __state = cold?.DampenEntries?.Length ?? 0;

    private static void RemoveDampenedDefendBlock(ref CombatHotState s, HotColdSidecar? cold, HotRules rules, int __state)
    {
        if (cold?.DampenEntries is not { } entries
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.DefendUpgrade)
            return;

        for (int i = __state; i < entries.Length; i++)
        {
            HotDampenEntry entry = entries[i];
            if (entry.OriginalUpgrade <= 1)
                continue;
            int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, entry.CardUid);
            if (index >= 0 && IsUpgradeableBasicDefend(rules.Cards[s.Cards[index].CardDefId]))
                s.Cards[index].Var1Delta -= (short)(3 * (entry.OriginalUpgrade - 1));
        }
    }

    private static void EnableDefendUpgrades(HotRootBuilder.BuilderContext ctx)
    {
        foreach (HotCardDef def in ctx.Cards)
            if (IsUpgradeableBasicDefend(def))
                SetDefendMaxUpgradeLevel(def, byte.MaxValue);
    }

    private static bool IsUpgradeableBasicDefend(HotCardDef def)
        => def.Rarity == CardRarity.Basic && def.IsDefendTag;

    private static void AddDefendUpgradeBlock(ref CombatHotState s, HotRules rules, int cardIdx, bool __result)
    {
        if (!__result || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.DefendUpgrade)
            return;

        ref HotCard card = ref s.Cards[cardIdx];
        if (card.UpgradeLevel > 1 && IsUpgradeableBasicDefend(rules.Cards[card.CardDefId]))
            card.Var1Delta += 3;
    }
}
