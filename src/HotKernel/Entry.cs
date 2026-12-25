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
            CheckBinary(typeof(AbstractModel).Assembly, "game 0.115.0 (Windows)",
                "395DC11003EA6ABED934D9CE13CEC62C151715B30399A0D7805978A4E3BDBBF0");
            CheckBinary(RequireAssembly("CombatSolver"), "CombatSolver 1.1.1",
                "9B58B2285348D4763FCAE18B36FE1A342E2D6EFE92853812A1F1955AC7C05CA5");
            CheckBinary(RequireAssembly("HextechRunes"), "HextechRunes 0.10.5, 0.10.6, or 0.11.0",
                "51C1E6EFF53F9E92347B5BED3EFFD4C1764BB94B2877A15EE4B0E3EE7F3E1606",
                "BB7C74E2BCC4324A6A6B4EA7A46A6084B2081634C298BEE0CFB8259A5BFE1780",
                "5172512E86558BADCE4E4CBDA016627AFB881B2AFAD759FEA0A24BD782849BB6");
            CheckBinary(RequireAssembly("STS2-RitsuLib.Runtime"), "RitsuLib 0.6.19 or 0.6.21–0.6.23 or 0.6.26",
                "18F9E9B85B6DC915523FA7699A9E133AE0D3286F17606BDCE597CE3E2FCCBA3A",
                "D0460F21D1076A2D2695A3737C2DA775556B1BD96B7FD57096CD5428E9F1A15A",
                "EC9C8C8FE816DEE4E11A47E766B25F0117C9A76E8171AC45947A18FEFFDF4C2F",
                "EEDA7FBC78EAB3BF92C100C6EB197887B07EED183FED44F1ECEB890AFC893CB7",
                "FCD192D28B6B6C93320BEFA1C068ADA5FE6CBCB129F29D3C7D636DC0728013EF");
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
            try
            {
                harmony.UnpatchAll(harmony.Id);
            }
            catch (Exception rollbackError)
            {
                Log.Error($"[HextechSolverCompat] Patch rollback failed: {rollbackError}");
            }
            throw;
        }
    }

    private static Assembly RequireAssembly(string name)
        => AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(assembly => assembly.GetName().Name == name)
            ?? throw new NotSupportedException($"Required assembly {name} is not loaded.");

    private static void CheckBinary(Assembly assembly, string version, params string[] expected)
    {
        using var file = File.OpenRead(assembly.Location);
        if (!expected.Contains(Convert.ToHexString(SHA256.HashData(file)), StringComparer.Ordinal))
            throw new NotSupportedException($"The installed binary for {version} differs from the reviewed build.");
    }
}
