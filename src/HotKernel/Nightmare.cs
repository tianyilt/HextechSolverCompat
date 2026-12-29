using System.Reflection.Emit;
using CombatSolver.HotKernel;
using HarmonyLib;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    private static void InstallNightmare(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HotCombatEngine), nameof(HotCombatEngine.TriggerOrbPassive)),
            transpiler: new HarmonyMethod(typeof(HotKernelBridge), nameof(HookDarkOrbCharge)));
    }

    private static IEnumerable<CodeInstruction> HookDarkOrbCharge(IEnumerable<CodeInstruction> instructions)
    {
        var chargeField = AccessTools.DeclaredField(typeof(HotOrb), nameof(HotOrb.EvokeVal));
        var replacement = AccessTools.DeclaredMethod(typeof(HotKernelBridge), nameof(ChargeDarkOrbAndApplyNightmare));
        bool patched = false;
        foreach (CodeInstruction instruction in instructions)
        {
            // The Dark case is the first store to EvokeVal. The later store is Glass.
            if (!patched && instruction.StoresField(chargeField))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Ldarg_3);
                yield return new CodeInstruction(OpCodes.Call, replacement);
                patched = true;
            }
            else
                yield return instruction;
        }

        if (!patched)
            throw new InvalidOperationException("Could not locate Dark Orb's passive charge update.");
    }

    private static void ChargeDarkOrbAndApplyNightmare(ref HotOrb orb, int charge,
        ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch)
    {
        orb.EvokeVal = charge;
        if (s.Player.CurrentHp <= 0 || !CapturedRules.TryGetValue(rules.RulesSnapshot, out CombatEffects? effects)
            || !effects.Powers.Nightmare)
            return;

        int weakest = -1;
        int lowestHp = int.MaxValue;
        for (int i = 0; i < s.RosterCount; i++)
        {
            byte slot = s.ActiveEnemyRoster[i];
            ref readonly HotCreature enemy = ref s.Enemies[slot].Vital;
            if ((enemy.Flags & HotCreatureFlags.Alive) == 0 || enemy.CurrentHp <= 0
                || (weakest >= 0 && enemy.CurrentHp >= lowestHp))
                continue;

            weakest = slot;
            lowestHp = enemy.CurrentHp;
        }

        if (weakest >= 0)
            HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot: 0,
                targetSlot: (byte)(3 + weakest), baseDamage: charge, isPoweredAttack: false);
    }
}
