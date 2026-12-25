using System;
using BepInEx;
using BepInEx.MelonLoader.Loader;
using MLCore = MelonLoader.Core;

namespace BepInEx.MelonLoader.Loader.UnityMono
{
    [BepInPlugin("BepInEx.MelonLoader.Loader.UnityMono", "MelonLoader 0.7.5 Bridge (GEclipseKnight)", "3.0.1")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            if (!BridgeDiagnostics.RunChecksAndSort(Logger, true))
                return;

            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                if (args.Name.Contains("MelonLoader"))
                    return typeof(MLCore).Assembly;
                return null;
            };

            global::MelonLoader.MelonLogger.BepInExLog = Logger;
            MLCore.Initialize(Config, false);
            MLCore.PreSetup();
            MLCore.Start();
            gameObject.AddComponent<BridgeOverlay>();
        }
    }
}
