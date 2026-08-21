using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Preloader.Core.Patching;
using Mono.Cecil;

namespace BepInExInteropPatcher;

// BasePatcher marker so BepInEx loads this DLL - and fires the module
// initializer below - before AssemblyPatcher reads BepInEx/interop/. The
// fix is applied on disk here, bypassing AssemblyPatcher's pipeline entirely.
[PatcherPluginInfo("cohojet.bepinexinteroppatcher", "BepInEx Interop Patcher", "1.0.0")]
public sealed class InteropPatcher : BasePatcher
{
#pragma warning disable CA2255 // intentional: this is our hook to run before AssemblyPatcher
    [ModuleInitializer]
    internal static void Run()
    {
        var log = Logger.CreateLogSource("BepInEx Interop Patcher");
        var interopPath = Path.Combine(Paths.BepInExRootPath, "interop");
        if (!Directory.Exists(interopPath))
        {
            return;
        }

        foreach (var dllPath in Directory.GetFiles(interopPath, "*.dll", SearchOption.TopDirectoryOnly))
        {
            // Already loaded and locked by Il2CppInteropRuntime's own bootstrapping.
            if (string.Equals(Path.GetFileName(dllPath), "Il2Cppmscorlib.dll", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                PatchAssembly(dllPath, log);
            }
            catch (Exception ex)
            {
                log.LogError($"{Path.GetFileName(dllPath)}: {ex}");
            }
        }
    }
#pragma warning restore CA2255

    private static void PatchAssembly(string dllPath, ManualLogSource log)
    {
        var original = File.ReadAllBytes(dllPath);

        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(dllPath));

        var readerParameters = new ReaderParameters { AssemblyResolver = resolver };
        using var readStream = new MemoryStream(original, writable: false);
        using var assembly = AssemblyDefinition.ReadAssembly(readStream, readerParameters);

        var headerLogged = false;
        var patched = InteropDeduplicator.Deduplicate(assembly, message =>
        {
            if (!headerLogged)
            {
                log.LogInfo($"[{Path.GetFileName(dllPath)}]");
                headerLogged = true;
            }

            log.LogInfo(message);
        });

        if (!patched)
        {
            return;
        }

        using var writeStream = new MemoryStream();
        assembly.Write(writeStream);

        try
        {
            File.WriteAllBytes(dllPath, writeStream.ToArray());
        }
        catch (IOException)
        {
            // Some other interop DLL may also be locked by the runtime by this point.
            log.LogWarning($"[{Path.GetFileName(dllPath)}] already locked by the runtime, left unpatched");
        }
    }
}
