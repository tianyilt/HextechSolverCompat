using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace HextechSolverCompat;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    public static void Initialize()
    {
        try
        {
            CheckBinary(typeof(AbstractModel).Assembly, "game 0.114.0 (Windows)",
                "DDCEB87905B6096DEB7BE975922E24A53992453675DF26DF545B1C46B1826C5D");
            CheckBinary(RequireAssembly("CombatSolver"), "CombatSolver 1.0.9",
                "B6B07A060717CCC1DF6F5A08D24E0231377C4D64BC2EC61AE2D16E9E075EA58F");
            CheckBinary(RequireAssembly("HextechRunes"), "HextechRunes 0.10.3",
                "95D80C678E939CB1DDE3930ECF4A6848BDADA4288BC57D7E724507F8F055D7E4");
            CheckBinary(RequireAssembly("STS2-RitsuLib.Runtime"), "RitsuLib 0.6.16",
                "0321A315F0B110267B57F15BC792AE0AFA95B0059C125E696EEF48A4F56C39F4");
            InstallPatches();
            Log.Info("[HextechSolverCompat] Managed HotKernel bridge ready.");
        }
        catch (Exception error)
        {
            Log.Error($"[HextechSolverCompat] Bridge unavailable: {error}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InstallPatches()
    {
        var harmony = new Harmony("HextechSolverCompat");
        try
        {
            HotKernelBridge.Install(harmony);
        }
        catch
        {
            harmony.UnpatchAll(harmony.Id);
            throw;
        }
    }

    private static Assembly RequireAssembly(string name)
        => AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(assembly => assembly.GetName().Name == name)
            ?? throw new NotSupportedException($"Required assembly {name} is not loaded.");

    private static void CheckBinary(Assembly assembly, string version, string expected)
    {
        using var file = File.OpenRead(assembly.Location);
        if (Convert.ToHexString(SHA256.HashData(file)) != expected)
            throw new NotSupportedException($"The installed binary for {version} differs from the reviewed build.");
    }
}
