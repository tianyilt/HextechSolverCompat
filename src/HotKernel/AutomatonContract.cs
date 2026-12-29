using CombatSolver.HotKernel;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallAutomatonContract(Harmony harmony)
    {
        var channel = AccessTools.DeclaredMethod(typeof(HotCombatEngine), "ChannelOrb",
            [typeof(CombatHotState).MakeByRefType(), typeof(HotColdSidecar).MakeByRefType(),
                typeof(HotRules), typeof(HotExecScratch), typeof(byte)]);
        harmony.Patch(channel, prefix: new HarmonyMethod(typeof(HotKernelBridge), nameof(ConvertAutomatonOrb)));
    }

    private static bool HasAutomatonOrbConversion(RelicModel contract)
    {
        var channel = AccessTools.DeclaredMethod(typeof(OrbCmd), nameof(OrbCmd.Channel),
            [typeof(PlayerChoiceContext), typeof(OrbModel), typeof(Player)]);
        return Harmony.GetPatchInfo(channel)?.Prefixes.Any(patch =>
            patch.PatchMethod.DeclaringType is { } type && type.Assembly == contract.GetType().Assembly
            && type.FullName == "HextechRunesSponsorPack.AbyssalContractPatches+AutomatonChannelPatch") == true;
    }

    private static void ConvertAutomatonOrb(HotRules rules, ref byte orbTypeId)
    {
        if (orbTypeId != 0 && CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            && effects.Powers.AutomatonConvertsOrbs)
            orbTypeId = rules.GetOrbDefId(HotOrbId.Lightning);
    }

    private static void DefineAutomatonContract(HotRootBuilder.BuilderContext ctx, string entry, bool convertsOrbs)
    {
        int index = ctx.Relics.FindIndex(def => def.Entry == entry);
        if (index < 0)
            throw Unsupported("Automaton Abyssal Contract definition could not be captured");

        if (convertsOrbs)
            ctx.EnsureOrbDef(ModelDb.Orb<LightningOrb>());

        ctx.Relics[index] = CreateBridgeRelic((ushort)index, entry, HotHookMask.BeforeTurnEnd, false);
    }

    private static void ApplyAutomatonContract(ref CombatHotState s, ref HotColdSidecar? cold,
        HotRules rules, HotExecScratch scratch, HotHookMask hook, byte activeRelicIdx, in HotHookArgs args)
    {
        if (hook != HotHookMask.BeforeTurnEnd || args.Side != HotCombatSide.Player
            || activeRelicIdx >= rules.ActiveRelics.Length || s.Player.CurrentHp <= 0 || scratch.NeedsChoice
            || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || effects.Powers.AutomatonContractEntry is not { } entry
            || rules.Relics[rules.ActiveRelics[activeRelicIdx].RelicDefId].Entry != entry)
            return;

        int orbCount = ReadOrbCount(in s);
        if (orbCount > 0)
            HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot: 0, targetSlot: 0,
                baseDamage: orbCount, isPoweredAttack: false);
    }
}
