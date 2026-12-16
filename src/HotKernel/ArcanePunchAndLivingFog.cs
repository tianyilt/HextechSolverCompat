using System.Reflection;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private sealed record ArcanePunchEffect(string Entry, int Attacks, int Energy);

    private static ArcanePunchEffect CaptureArcanePunch(ArcanePunchRune rune)
    {
        int attacks = rune.DynamicVars["AttacksPerEnergy"].IntValue;
        decimal energy = rune.DynamicVars.Energy.BaseValue;
        if (attacks <= 0 || energy != decimal.Truncate(energy) || energy is < 0 or > int.MaxValue)
            throw Unsupported("Arcane Punch uses an unsupported Attack threshold or Energy amount");

        return new(rune.Id.Entry, attacks, (int)energy);
    }

    private static void DefineArcanePunch(HotRootBuilder.BuilderContext ctx, ArcanePunchEffect effect)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == effect.Entry);
        if (index < 0)
            throw Unsupported("Arcane Punch definition could not be captured");

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, effect.Entry, HotHookMask.AfterCardPlayed, true);
    }

    private static void ApplyArcanePunch(ref CombatHotState s, HotRules rules, byte activeRelicIdx, in HotHookArgs args)
    {
        if (args.ActorSlot != 0 || args.CardDefId == 0 || rules.Cards[args.CardDefId].Type != CardType.Attack
            || activeRelicIdx >= rules.ActiveRelics.Length
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.ArcanePunch is not { } punch)
            return;

        HotActiveRelic relic = rules.ActiveRelics[activeRelicIdx];
        if (relic.StateSlot >= s.RelicStateCount || rules.Relics[relic.RelicDefId].Entry != punch.Entry)
            return;

        int attacks = ++s.RelicStates[relic.StateSlot].Current;
        if (attacks % punch.Attacks == 0 && s.Player.CurrentHp > 0 && punch.Energy > 0)
            HotCombatEngine.GainEnergy(ref s, rules, punch.Energy);
    }

    private static void InstallLivingFog(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CheckShouldPlayRestrictions"),
            postfix: new HarmonyMethod(typeof(HotKernelBridge), nameof(LimitLivingFogSkills)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplacePlayRestrictionSpanIndexers)));
    }

    private static IEnumerable<CodeInstruction> ReplacePlayRestrictionSpanIndexers(IEnumerable<CodeInstruction> instructions)
    {
        // Use the adapter's compiled span accessor so MonoMod can emit the patched method.
        MethodInfo readItem = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReadSpanItem));
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.operand is MethodInfo { Name: "get_Item", DeclaringType: { IsConstructedGenericType: true } span }
                && span.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>))
                instruction.operand = readItem.MakeGenericMethod(span.GetGenericArguments());
            yield return instruction;
        }
    }

    private static void LimitLivingFogSkills(in CombatHotState s, HotCardDef def, HotRules rules, ref bool __result)
    {
        if (__result && def.Type == CardType.Skill
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.LivingFogSlot >= 0
            && s.RelicStates[effects.Powers.LivingFogSlot].Current >= LivingFogEnemyHex.SkillLimit)
            __result = false;
    }
}
