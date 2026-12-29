using System.Reflection;
using System.Reflection.Emit;
using CombatSolver;
using CombatSolver.HotKernel;
using CombatSolver.HotSearch;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Entities.Players;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    [ThreadStatic] private static HotExecScratch? _preludeChoiceScratch;
    [ThreadStatic] private static int _preludeChoiceCount;

    private static bool HasOpeningPrelude(Player player)
        => player.PlayerCombatState is { TurnNumber: <= 1 }
            && HextechPlayerContextHelper.IsFoolPlayer(player)
            && player.GetRelic<PreludeRune>() is { IsMelted: false };

    private static void InstallPrelude(Harmony harmony)
    {
        Patch(harmony, typeof(PlayerTurnSetupCoordinator), nameof(PlayerTurnSetupCoordinator.RequiresSolverChoice),
            postfix: nameof(RequirePreludeSetup));
        var draw = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "DrawCards" && method.GetParameters().Length == 8);
        harmony.Patch(draw, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ReplacePreludeDraw)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotPlanMaterializer), "ResolvePromptMetadata"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(DescribePreludePrompt)));
    }

    private static void RequirePreludeSetup(Player player, ref bool __result)
        => __result |= HasOpeningPrelude(player) || HasOpeningColorDiscovery(player);

    private static bool ReplacePreludeDraw(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, int drawCount, bool fromHandDraw,
        ref ushort lastDrawnCardDefId, ref int __result)
    {
        if (!fromHandDraw || s.PlayerTurnNumber != 1 || drawCount <= 0 || scratch.NeedsChoice
            || HotCombatEngine.IsOverOrEnding(in s)
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.Prelude)
            return true;

        _preludeChoiceScratch = null;
        __result = 0;
        lastDrawnCardDefId = 0;
        if (s.DrawCount == 0 && s.DiscardCount > 0)
        {
            HotPiles.ShuffleDiscardIntoDraw(ref s, rules, scratch, cold);
            if ((s.ActiveHookMask & (ulong)HotHookMask.AfterShuffle) != 0)
            {
                HotHookArgs args = new() { ActorSlot = 0 };
                HotCombatEngine.DispatchHooks(ref s, ref cold, rules, scratch, HotHookMask.AfterShuffle, ref args);
                if (scratch.NeedsChoice)
                    return false;
            }
        }

        int maxHand = s.MaxHandSize > 0 ? s.MaxHandSize : 10;
        var (count, needsSelection) = PreludeRune.GetCardsToAdd(drawCount, s.HandCount, maxHand, s.DrawCount);
        if (!needsSelection)
        {
            for (int i = 0; i < count; i++)
                HotPiles.MoveCard(ref s, s.DrawStart, HotPileKind.Hand, s.HandCount);
            return false;
        }

        if (count > HotLimits.MaxChoicesPerAction)
            throw new HotCapacityExceededException("Prelude's opening hand exceeds the solver's selection limit.");

        Span<ushort> selected = stackalloc ushort[count];
        scratch.BeginChoiceGroup(HotChoiceGroupFlags.MultiPick);
        for (int i = 0; i < count; i++)
        {
            if (!HotCombatEngine.RequestChoiceExcluding(ref s, scratch, HotChoiceKind.DrawPile, 0, 1, 1,
                selected[..i], out HotChoiceSelection choice, cold: cold, intent: HotChoiceIntent.ToHand))
            {
                _preludeChoiceScratch = scratch;
                _preludeChoiceCount = count;
                return false;
            }
            selected[i] = choice.CardUidOrIndex;
        }
        scratch.EndChoiceGroup();
        // Native setup pauses on the picker while side-start callbacks run.
        HotCombatEngine.FlushDeferredPlayerSideTurnStartIfInSetup(ref s, ref cold, rules, scratch);
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
            return false;
        foreach (ushort uid in selected)
        {
            int index = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, uid);
            if (index >= 0)
                HotPiles.MoveCard(ref s, index, HotPileKind.Hand, s.HandCount);
        }
        return false;
    }

    private static int GetPreludePromptCount(HotExecScratch scratch, HotChoiceKind kind, PlanChoiceTiming timing)
        => ReferenceEquals(_preludeChoiceScratch, scratch) && scratch.NeedsChoice
            && kind == HotChoiceKind.DrawPile && timing == PlanChoiceTiming.PlayerTurnStart
            ? _preludeChoiceCount : 0;

    private static IEnumerable<CodeInstruction> DescribePreludePrompt(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
    {
        // Return the stock prompt record so plan grouping and native playback use one multi-pick.
        var metadata = ((MethodInfo)original).ReturnType;
        var constructor = AccessTools.Constructor(metadata,
            [typeof(string), typeof(PlanChoiceEffect), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(int), typeof(bool)]);
        if (constructor == null)
            throw new InvalidOperationException("Could not locate CombatSolver's setup prompt metadata constructor.");

        var code = instructions.ToList();
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.operand is MethodInfo getter && getter.Name == "get_Item"
                && getter.DeclaringType is { IsConstructedGenericType: true } span
                && span.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>))
                instruction.operand = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ReadSpanItem))
                    .MakeGenericMethod(span.GetGenericArguments());
        }

        LocalBuilder count = generator.DeclareLocal(typeof(int));
        LocalBuilder discovery = generator.DeclareLocal(typeof(string));
        Label stock = generator.DefineLabel();
        Label prelude = generator.DefineLabel();
        code[0].labels.Add(stock);
        return new CodeInstruction[]
        {
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Ldarg_S, (byte)6), new(OpCodes.Ldarg_S, (byte)8),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(GetColorDiscoveryPrompt))),
            new(OpCodes.Stloc, discovery), new(OpCodes.Ldloc, discovery), new(OpCodes.Brfalse, prelude),
            new(OpCodes.Ldloc, discovery), new(OpCodes.Ldc_I4, (int)PlanChoiceEffect.GenerateToHand),
            new(OpCodes.Ldc_I4_1), new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0),
            new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0), new(OpCodes.Newobj, constructor), new(OpCodes.Ret),
            new CodeInstruction(OpCodes.Ldarg_S, (byte)4).WithLabels(prelude),
            new(OpCodes.Ldarg_S, (byte)6), new(OpCodes.Ldarg_S, (byte)8),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(GetPreludePromptCount))),
            new(OpCodes.Stloc, count), new(OpCodes.Ldloc, count), new(OpCodes.Brfalse, stock),
            new(OpCodes.Ldstr, "PRELUDE_RUNE"), new(OpCodes.Ldc_I4, (int)PlanChoiceEffect.MoveToHand),
            new(OpCodes.Ldloc, count), new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0),
            new(OpCodes.Ldc_I4_0), new(OpCodes.Ldc_I4_0), new(OpCodes.Newobj, constructor), new(OpCodes.Ret),
        }.Concat(code);
    }
}
