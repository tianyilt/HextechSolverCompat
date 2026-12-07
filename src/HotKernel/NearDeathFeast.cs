using System.Linq.Expressions;
using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private const string FeastStatePrefix = "HEXTECH_COMPAT_FEAST_";
    private const int FeastUnchanged = int.MinValue;
    private const int FeastKilled = -1;

    private static void InstallNearDeathFeast(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), "SettleDamageTarget"),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(InstallFeastDamageSettlement)));
        var compactBlock = AccessTools.GetDeclaredMethods(typeof(HotCombatEngine))
            .Single(method => method.Name == nameof(HotCombatEngine.GainBlock) && method.GetParameters().Length == 5);
        harmony.Patch(compactBlock, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(BlockFeastingEnemyBlock)));
        var fullBlock = AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.GainBlockInternal));
        harmony.Patch(fullBlock, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(BlockFeastingEnemyBlock)));
        Patch(harmony, typeof(HotCombatEngine), nameof(HotCombatEngine.KillCreature), prefix: nameof(ClearFeastOnExecution));
        Patch(harmony, typeof(HotMonsters), "PurgeReclaimedEnemySlotState", prefix: nameof(ClearFeastOnSlotReuse));
        Patch(harmony, typeof(HotMonsters), "ResolveReviveMove", postfix: nameof(ClearFeastOnRevival));
    }

    private static PowerEffects AddFeastState(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot,
        List<HotActiveRelic> activeRelics, List<ushort> activeRelicDefIds, RootCapture capture, PowerEffects powers)
    {
        ctx.EnsurePowerDef(ModelDb.Power<StrengthPower>());
        int first = hot.RelicStateCount;
        var tracking = capture.Modifier!.CombatTracking;
        for (int i = 0; i < HotLimits.MaxEnemies; i++)
        {
            int slot = AddEnemyProcSlot(ctx, ref hot, activeRelics, activeRelicDefIds,
                FeastStatePrefix + i, HotHookMask.None, 0);
            if (i >= hot.EnemyCount)
                continue;
            uint id = hot.Enemies[i].Vital.CombatId;
            if (tracking.NearDeathFeastEnemyDebt.TryGetValue(id, out int debt))
            {
                hot.RelicStates[slot].Current = debt + 1;
                hot.RelicStates[slot].PreviousOrAux = tracking.NearDeathFeastEnemyStrength.GetValueOrDefault(id);
            }
        }
        return powers with { FeastSlot = first };
    }

    private static IEnumerable<CodeInstruction> InstallFeastDamageSettlement(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var preview = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "PreviewHpLoss");
        var consumeBuffer = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ConsumeDamageBuffer");
        var previewOverride = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(PreviewFeastDamage))
            .MakeGenericMethod(preview.ReturnType);
        var commit = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(CommitFeastDamage));
        List<CodeInstruction> code = instructions.ToList();
        int previewIndex = code.FindLastIndex(instruction => instruction.Calls(preview));
        int bufferIndex = code.FindLastIndex(instruction => instruction.Calls(consumeBuffer));
        if (previewIndex < 0 || bufferIndex <= previewIndex
            || code.Count(instruction => instruction.Calls(preview)) != 3
            || code.Count(instruction => instruction.Calls(consumeBuffer)) != 2)
            throw new InvalidOperationException("Could not locate Near-Death Feast damage settlement sites.");

        LocalBuilder debt = generator.DeclareLocal(typeof(int));
        // Only the final receiver can be an enemy. The other previews are for pet redirection.
        code.InsertRange(bufferIndex + 1,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Ldarg_S, (byte)5), new(OpCodes.Ldloc, debt), new(OpCodes.Call, commit),
        ]);
        var loadState = new CodeInstruction(OpCodes.Ldarg_0);
        loadState.labels.AddRange(code[previewIndex].labels);
        code[previewIndex].labels.Clear();
        code[previewIndex].operand = previewOverride;
        code.InsertRange(previewIndex,
        [
            loadState, new(OpCodes.Ldarg_2), new(OpCodes.Ldloca, debt),
        ]);
        return code;
    }

    // Keep the pinned solver's private result type and its stock calculation for ordinary damage.
    private static class FeastDamageResult<T>
    {
        internal static readonly Func<byte, int, decimal, T> Stock =
            AccessTools.DeclaredMethod(typeof(HotCombatEngine), "PreviewHpLoss").CreateDelegate<Func<byte, int, decimal, T>>();
        internal static readonly Func<byte, int, int, bool, T> Create = CreateFactory();

        private static Func<byte, int, int, bool, T> CreateFactory()
        {
            var constructor = AccessTools.Constructor(typeof(T),
                [typeof(byte), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(bool), typeof(bool)]);
            var receiver = Expression.Parameter(typeof(byte));
            var unblocked = Expression.Parameter(typeof(int));
            var overkill = Expression.Parameter(typeof(int));
            var killed = Expression.Parameter(typeof(bool));
            return Expression.Lambda<Func<byte, int, int, bool, T>>(
                Expression.New(constructor, receiver, unblocked, overkill, killed,
                    Expression.Constant(0), Expression.Constant(false), Expression.Constant(false)),
                receiver, unblocked, overkill, killed).Compile();
        }
    }

    private static T PreviewFeastDamage<T>(byte receiver, int currentHp, decimal amount,
        ref CombatHotState s, HotRules rules, out int debt)
    {
        debt = FeastUnchanged;
        if (receiver >= 3 && amount > 0 && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.FeastSlot >= 0)
        {
            ref HotRelicState state = ref s.RelicStates[effects.Powers.FeastSlot + receiver - 3];
            bool dying = currentHp == 1 && state.Current > 0;
            if (!dying && state.Current > 0)
                debt = FeastKilled; // Clear debt left by a direct positive HP write.
            if (dying || HextechNearDeathHpLoss.ToHpLoss(amount) >= currentHp)
            {
                int maxHp = s.Enemies[receiver - 3].Vital.MaxHp;
                int limit = (int)Math.Max(1L, maxHp * (long)effects.Powers.FeastTier / 20);
                HextechNearDeathHpLoss outcome = HextechNearDeathHpLoss.Resolve(dying, state.Current - 1, currentHp, amount, limit);
                debt = outcome.Killed ? FeastKilled : outcome.Debt;
                return FeastDamageResult<T>.Create(receiver, outcome.HpLoss, outcome.OverkillDamage, outcome.Killed);
            }
        }
        return FeastDamageResult<T>.Stock(receiver, currentHp, amount);
    }

    private static void CommitFeastDamage(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules,
        HotExecScratch scratch, byte receiver, int debt)
    {
        if (debt == FeastUnchanged)
            return;
        int stateSlot = GetFeastSlot(in s, rules, receiver);
        if (stateSlot < 0)
            return;
        ref HotRelicState state = ref s.RelicStates[stateSlot];
        if (debt == FeastKilled)
        {
            state = default;
            return;
        }

        s.Enemies[receiver - 3].Vital.CurrentHp = 1;
        state.Current = debt + 1;
        int delta = debt - state.PreviousOrAux;
        if (delta > 0)
        {
            state.PreviousOrAux = debt;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, receiver, receiver, HotPowerId.StrengthPower, delta);
        }
    }

    private static int GetFeastSlot(in CombatHotState s, HotRules rules, byte targetSlot)
    {
        if (targetSlot >= 3 && targetSlot - 3 < s.EnemyCount
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.FeastSlot >= 0)
            return effects.Powers.FeastSlot + targetSlot - 3;
        return -1;
    }

    private static bool IsEnemyFeasting(in CombatHotState s, HotRules rules, byte targetSlot)
    {
        int slot = GetFeastSlot(in s, rules, targetSlot);
        if (slot < 0 || s.Enemies[targetSlot - 3].Vital.CurrentHp != 1 || s.RelicStates[slot].Current <= 0)
            return false;

        CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects);
        int tier = effects!.Powers.FeastTier;
        int limit = (int)Math.Max(1L, s.Enemies[targetSlot - 3].Vital.MaxHp * (long)tier / 20);
        return s.RelicStates[slot].Current - 1 < limit;
    }

    private static bool BlockFeastingEnemyBlock(ref CombatHotState s, HotRules rules, byte targetSlot, ref int __result)
    {
        if (!IsEnemyFeasting(in s, rules, targetSlot))
            return true;
        __result = 0;
        return false;
    }

    private static void ClearFeastOnExecution(ref CombatHotState s, HotRules rules, byte targetSlot)
    {
        int stateSlot = GetFeastSlot(in s, rules, targetSlot);
        if (stateSlot >= 0 && (s.Enemies[targetSlot - 3].Vital.Flags & HotCreatureFlags.Alive) != 0)
        {
            s.RelicStates[stateSlot] = default;
            s.Enemies[targetSlot - 3].Vital.CurrentHp = 0;
        }
    }

    private static void ClearFeastOnSlotReuse(ref CombatHotState s, HotRules rules, byte reclaimedSlot)
    {
        int stateSlot = GetFeastSlot(in s, rules, (byte)(3 + reclaimedSlot));
        if (stateSlot >= 0)
            s.RelicStates[stateSlot] = default;
    }

    private static void ClearFeastOnRevival(ref CombatHotState s, HotRules rules, byte slot)
    {
        if (s.Enemies[slot].Vital.CurrentHp > 1)
            ClearFeastOnSlotReuse(ref s, rules, slot);
    }
}
