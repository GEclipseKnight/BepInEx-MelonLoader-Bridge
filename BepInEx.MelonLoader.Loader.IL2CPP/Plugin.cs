using System;
using System.IO;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using BepInEx;
using BepInEx.MelonLoader.Loader;
using MLCore = MelonLoader.Core;

namespace BepInEx.MelonLoader.Loader.IL2CPP
{
    [BepInPlugin("com.geclipseknight.melonloader.bridge.il2cpp", "MelonLoader 0.7.5 Bridge (GEclipseKnight)", "3.0.1")]
    public class Plugin : BasePlugin
    {
        public override void Load()
        {
            if (!BridgeDiagnostics.RunChecksAndSort(Log, false))
                return;

            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.FullName == args.Name)
                        return asm;
                }

                if (args.Name.Contains("MelonLoader"))
                    return typeof(MLCore).Assembly;

                string assemblyName = new AssemblyName(args.Name).Name + ".dll";
                string corePath = Path.Combine(Paths.BepInExRootPath, "core", assemblyName);
                string interopPath = Path.Combine(Paths.BepInExRootPath, "interop", assemblyName);

                if (File.Exists(corePath))
                    return Assembly.LoadFrom(corePath);

                if (File.Exists(interopPath))
                    return Assembly.LoadFrom(interopPath);

                return null;
            };

            global::MelonLoader.MelonLogger.BepInExLog = Log;
            MLCore.Initialize(Config, true);
            MLCore.PreSetup();
            MLCore.Start();
            BridgeOverlay.StartHotkeyListener();
        }
    }
}
