using System.Reflection;
using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string MindStateEntry = "HEXTECH_COMPAT_MIND_OVER_MATTER";

    private static void InstallAdditionalEffects(Harmony harmony)
    {
        Patch(harmony, typeof(HotRootBuilder), "FinalizeRules", prefix: nameof(AddBranchState));
        Patch(harmony, typeof(HotCombatEngine), "ResetPlayerTurnCounters", postfix: nameof(ResetMindDraw));
        Patch(harmony, typeof(HotRelics), nameof(HotRelics.DispatchRelicHook), prefix: nameof(DispatchTapDance));
        Patch(harmony, typeof(HotCombatEngine), "ComputeModifiedBlockDecimal", postfix: nameof(ModifyStatsBlock));
        Patch(harmony, typeof(HotMonsters), "ApplyAfterCreatureAddedHooks", postfix: nameof(ApplyStatsOnSpawn));

        MethodInfo heal = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "HealCreature" && method.GetParameters().Length == 6);
        harmony.Patch(heal, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ModifyStatsHeal)));

        MethodInfo draw = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == "DrawCards" && method.GetParameters().Length == 8);
        harmony.Patch(draw, transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallMindDrawHook)));
    }

    private static void AddBranchState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds)
    {
        if (_capture is not { } capture)
            return;

        AddSoulAndEnemyBranchState(ctx, ref hot, activeRelics, activeRelicDefIds);
        capture = _capture!;

        if (capture.Effects.TapDanceEntry is { } tapEntry)
        {
            int index = ctx.Relics.FindIndex(def => def.Entry == tapEntry);
            if (index < 0)
                throw Unsupported("Tap Dance definition could not be captured");
            ctx.Relics[index] = new HotRelicDef
            {
                DefId = (ushort)index,
                Entry = tapEntry,
                HookMask = HotHookMask.AfterCardPlayed,
                IsStateful = false,
                IsTracked = false,
                CanHealPlayer = false,
                CanGenerateUnknown = false,
            };
        }

        if (capture.Effects.MindCost == 0)
            return;

        if (hot.RelicStateCount >= HotLimits.MaxRelicStates || activeRelics.Count >= byte.MaxValue)
            throw Unsupported("Mind Over Matter requires one free solver state slot");

        // The solver already packs, hashes and stamps these counters per branch.
        // This definition only reserves a counter and has no simulated relic hooks.
        byte slot = hot.RelicStateCount++;
        var definition = new HotRelicDef
        {
            DefId = checked((ushort)ctx.Relics.Count),
            Entry = MindStateEntry,
            HookMask = HotHookMask.None,
            IsStateful = true,
            IsTracked = false,
            CanHealPlayer = false,
            CanGenerateUnknown = false,
        };
        ctx.Relics.Add(definition);
        activeRelics.Add(new HotActiveRelic(definition.DefId, slot));
        activeRelicDefIds.Add(definition.DefId);
        var modifier = capture.Modifier!;
        ulong playerId = modifier.ActiveRunState.Players[0].NetId;
        hot.RelicStates[slot] = new HotRelicState
        {
            Current = modifier.CombatTracking.MindOverMatterPlayersTriggeredThisTurn.Contains(playerId) ? 1 : 0,
        };
        _capture = capture with { Effects = capture.Effects with { MindSlot = slot } };
    }

    private static void DispatchTapDance(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (hook == HotHookMask.AfterCardPlayed && args.ActorSlot == 0
            && args.CardDefId > 0 && args.CardDefId < rules.Cards.Length
            && rules.Cards[args.CardDefId].Type == CardType.Attack
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.TapDanceEntry is { } tapEntry
            && activeRelicIdx < rules.ActiveRelics.Length
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == tapEntry)
        {
            HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, 1, fromHandDraw: false);
        }
    }

    private static IEnumerable<CodeInstruction> InstallMindDrawHook(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        MethodInfo slitherCost = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "CostSetThisCombat");
        int anchor = code.FindLastIndex(instruction => instruction.Calls(slitherCost));
        int next = anchor + 1;
        // Verified against the pinned 1.0.9 DLL. Local 7 holds the drawn card UID.
        // The shared join point after intrinsic draw effects increments the draw count.
        if (anchor < 0 || next + 3 >= code.Count || code[next].opcode != OpCodes.Ldloc_3
            || code[next + 1].opcode != OpCodes.Ldc_I4_1 || code[next + 2].opcode != OpCodes.Add
            || code[next + 3].opcode != OpCodes.Stloc_3)
            throw new InvalidOperationException("Could not locate the solver's post-draw hook.");

        var first = new CodeInstruction(OpCodes.Ldarg_0);
        first.labels.AddRange(code[next].labels);
        code[next].labels.Clear();
        code.InsertRange(next,
        [
            first, new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldloc_S, (byte)7),
            new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ApplyMindDraw))),
        ]);
        return code;
    }

    private static void ApplyMindDraw(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, ushort uid)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.MindSlot < 0 || s.Player.CurrentHp <= 0 || s.RelicStates[effects.MindSlot].Current != 0)
            return;

        // The first draw consumes the trigger even when the card costs X.
        s.RelicStates[effects.MindSlot].Current = 1;
        int index = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
        if (index >= 0 && (s.Cards[index].Flags & HotCardFlags.CostsX) == 0)
        {
            HotCostModifiers.AddEnergyModifierExact(ref s.Cards[index], ref cold, (short)effects.MindCost,
                isAbsolute: false,
                expiration: (int)(LocalCostModifierExpiration.EndOfTurn | LocalCostModifierExpiration.WhenPlayed),
                isReduceOnly: false);
        }
    }

    private static void ResetMindDraw(ref CombatHotState s, HotRules rules)
    {
        if (CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) && effects.MindSlot >= 0)
            s.RelicStates[effects.MindSlot].Current = 0;
    }

    private static void ModifyStatsBlock(HotRules rules, byte targetSlot, ref decimal __result)
    {
        if (targetSlot >= 3 && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            __result *= effects.StatsMultiplier;
    }

    private static void ModifyStatsHeal(HotRules rules, byte targetSlot, ref int amount)
    {
        if (targetSlot >= 3 && amount > 0 && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects))
            amount = (int)Math.Min(int.MaxValue, decimal.Truncate(amount * effects.StatsMultiplier));
    }

    private static void ApplyStatsOnSpawn(ref CombatHotState s, HotRules rules, byte newEnemySlot)
    {
        if (!CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects) || effects.StatsMultiplier == 1m)
            return;

        // Existing enemies already carry native scaling in the live snapshot.
        // Here the max-HP gain also increases current HP, except in marked Fur Coat rooms.
        ref HotCreature vital = ref s.Enemies[newEnemySlot].Vital;
        int maxHp = (int)Math.Clamp(decimal.Floor(vital.MaxHp * effects.StatsMultiplier), 1m, int.MaxValue);
        vital.CurrentHp = rules.IsFurCoatActiveInCurrentRoom && rules.HasRelic(HotRelicId.FurCoat)
            ? 1 : (int)Math.Min(maxHp, (long)vital.CurrentHp + maxHp - vital.MaxHp);
        vital.MaxHp = maxHp;
    }
}
