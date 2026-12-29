using System.Reflection;
using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallPlayerBlueCandleMedkit(Harmony harmony)
    {
        var patch = new HarmonyMethod(typeof(HotKernelBridge), nameof(ApplyBlueCandlePlayability));
        foreach (string name in new[] { "CanPlayCardIgnoringSetup", "EnumerateLegalActionsCore", "AutoPlayCard" })
            harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), name), transpiler: patch);
    }

    private static IEnumerable<CodeInstruction> ApplyBlueCandlePlayability(
        IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = ReplaceReadonlySpanIndexers(instructions).ToList();
        var keywords = AccessTools.Field(typeof(HotCard), nameof(HotCard.LocalKeywordsMask));
        int index = code.FindIndex(instruction => instruction.LoadsField(keywords));
        while (index >= 0 && (index + 2 >= code.Count
            || !code[index + 1].LoadsConstant((int)HotCardKeywordMask.Unplayable)
            || code[index + 2].opcode != OpCodes.And))
            index = code.FindIndex(index + 1, instruction => instruction.LoadsField(keywords));
        if (index < 0)
            throw new InvalidOperationException($"Could not locate the Unplayable check in {original.Name}.");

        bool auto = original.Name == nameof(HotCombatEngine.AutoPlayCard);
        var loadRules = new CodeInstruction(OpCodes.Ldarg_2);
        loadRules.labels.AddRange(code[index].labels);
        loadRules.blocks.AddRange(code[index].blocks);
        var replacement = new List<CodeInstruction> { loadRules };
        if (auto)
        {
            replacement.Add(new(OpCodes.Ldarg_0));
            replacement.Add(new(OpCodes.Ldarg_S, (byte)4));
        }
        replacement.Add(new(OpCodes.Call, AccessTools.DeclaredMethod(typeof(HotKernelBridge),
            auto ? nameof(IsBlueCandleAutoPlayBlocked) : nameof(IsBlueCandlePlayBlocked))));
        code.RemoveRange(index, 3);
        code.InsertRange(index, replacement);
        return code;
    }

    private static bool IsBlueCandleCard(HotRules rules, ushort cardDefId)
        => cardDefId != 0 && cardDefId < rules.Cards.Length
            && rules.Cards[cardDefId].Type is CardType.Status or CardType.Curse;

    private static bool IsPlayerBlueCandleActive(HotRules rules)
        => CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.PlayerBlueCandleEntry != null;

    private static bool IsBlueCandlePlayBlocked(in HotCard card, HotRules rules)
        => (card.LocalKeywordsMask & HotCardKeywordMask.Unplayable) != 0
            && !(IsBlueCandleCard(rules, card.CardDefId) && IsPlayerBlueCandleActive(rules));

    private static bool IsBlueCandleAutoPlayBlocked(in HotCard card, HotRules rules, in CombatHotState s, int cardIdx)
        => cardIdx < s.HandCount || (cardIdx >= s.PlayStart && cardIdx < s.PlayStart + s.PlayCount)
            ? IsBlueCandlePlayBlocked(in card, rules)
            : (card.LocalKeywordsMask & HotCardKeywordMask.Unplayable) != 0;

    private static void DefinePlayerBlueCandleMedkit(HotRootBuilder.BuilderContext ctx, string entry)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == entry);
        if (index < 0)
            throw Unsupported("Blue Candle Medkit definition could not be captured");
        ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry,
            HotHookMask.ModifyEnergyCost | HotHookMask.ModifyStarCost | HotHookMask.ModifyCardPlayResultLocation, false);
    }

    private static void ApplyBlueCandleResultPile(HotRules rules, byte activeRelicIdx, ref HotHookArgs args)
    {
        if (args.ActorSlot == 0 && args.ResultPile != byte.MaxValue && IsBlueCandleCard(rules, args.CardDefId)
            && activeRelicIdx < rules.ActiveRelics.Length
            && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry == effects.Powers.PlayerBlueCandleEntry)
            args.ResultPile = (byte)HotPileKind.Exhaust;
    }
}
