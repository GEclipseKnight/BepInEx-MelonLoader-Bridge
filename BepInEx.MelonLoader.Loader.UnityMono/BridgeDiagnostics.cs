using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Logging;

namespace BepInEx.MelonLoader.Loader
{
    internal static class BridgeDiagnostics
    {
        private static readonly byte[] SigMelonMod = Encoding.ASCII.GetBytes("MelonInfoAttribute");
        private static readonly byte[] SigMelonPlugin = Encoding.ASCII.GetBytes("MelonPluginInfoAttribute");
        private static readonly byte[] SigBepInEx = Encoding.ASCII.GetBytes("BepInPlugin");

        public static bool RunChecksAndSort(ManualLogSource log, bool isMonoBuild)
        {
            PrintGradientBanner(isMonoBuild);
            PrintGradientBanner(isMonoBuild);
            string gameRoot = Paths.GameRootPath;
            string mlRoot = Path.Combine(gameRoot, "MLLoader");
            string mlMods = Path.Combine(mlRoot, "Mods");
            string mlPlugins = Path.Combine(mlRoot, "Plugins");
            string mlUserLibs = Path.Combine(mlRoot, "UserLibs");
            string bepPlugins = Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins");

            if (IntPtr.Size != 8)
            {
                log.LogError("============================================================");
                log.LogError("[BepInEx-MelonLoader Bridge] 32-BIT GAME NOT SUPPORTED!");
                log.LogError("This bridge only supports 64-bit (x64) Unity games.");
                log.LogError("============================================================");
                return false;
            }

            bool hasGameAssembly = File.Exists(Path.Combine(gameRoot, "GameAssembly.dll"));
            bool hasMonoFolder = Directory.Exists(Path.Combine(gameRoot, "MonoBleedingEdge"))
                              || Directory.Exists(Path.Combine(gameRoot, "Mono"));

            if (isMonoBuild && hasGameAssembly)
            {
                log.LogError("============================================================");
                log.LogError("[BepInEx-MelonLoader Bridge] WRONG VERSION DETECTED!");
                log.LogError("You installed [UnityMono], but this game uses [IL2CPP] (GameAssembly.dll found).");
                log.LogError("FIX: Delete BepInEx & MLLoader folders and download 'UnityIL2CPP-x64'!");
                log.LogError("============================================================");
                return false;
            }

            if (!isMonoBuild && !hasGameAssembly && hasMonoFolder)
            {
                log.LogError("============================================================");
                log.LogError("[BepInEx-MelonLoader Bridge] WRONG VERSION DETECTED!");
                log.LogError("You installed [UnityIL2CPP], but this game uses [Unity Mono].");
                log.LogError("FIX: Delete BepInEx & MLLoader folders and download 'UnityMono-x64'!");
                log.LogError("============================================================");
                return false;
            }

            string[] conflictProxies = { "version.dll", "dobby.dll" };
            foreach (string proxy in conflictProxies)
            {
                if (File.Exists(Path.Combine(gameRoot, proxy)))
                {
                    log.LogWarning("[Bridge Warning] Found '" + proxy + "' in game root! If it is from an old MelonLoader install, delete it to avoid crashes.");
                }
            }

            if (Directory.Exists(Path.Combine(gameRoot, "MelonLoader")))
            {
                log.LogWarning("[Bridge Warning] Old 'MelonLoader' folder detected in game root! This bridge uses 'MLLoader' instead.");
            }

            Directory.CreateDirectory(mlMods);
            Directory.CreateDirectory(mlPlugins);
            Directory.CreateDirectory(mlUserLibs);
            Directory.CreateDirectory(bepPlugins);

            bool movedBepInExMod = false;
            SortFromFolder(gameRoot, mlMods, mlPlugins, bepPlugins, null, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "Mods"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "Plugins"), mlMods, mlPlugins, bepPlugins, mlPlugins, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "UserLibs"), mlMods, mlPlugins, bepPlugins, mlUserLibs, log, ref movedBepInExMod);

            CleanEmptyDir(Path.Combine(gameRoot, "Mods"));
            CleanEmptyDir(Path.Combine(gameRoot, "Plugins"));
            CleanEmptyDir(Path.Combine(gameRoot, "UserLibs"));

            string legacyUserData = Path.Combine(gameRoot, "UserData");
            string mlUserData = Path.Combine(mlRoot, "UserData");
            if (Directory.Exists(legacyUserData))
            {
                Directory.CreateDirectory(mlUserData);
                foreach (string udFile in Directory.GetFiles(legacyUserData))
                {
                    string destUd = Path.Combine(mlUserData, Path.GetFileName(udFile));
                    try { if (!File.Exists(destUd)) File.Move(udFile, destUd); } catch { }
                }
                CleanEmptyDir(legacyUserData);
            }

            string oldRipper = Path.Combine(Path.Combine(bepPlugins, "MelonLoader"), "AssetRipper.VersionUtilities.dll");
            if (File.Exists(oldRipper))
            {
                try { File.Delete(oldRipper); log.LogInfo("[Bridge Update] Removed legacy v3.0.0 library: AssetRipper.VersionUtilities.dll"); } catch { }
            }

            if (movedBepInExMod)
            {
                log.LogWarning("============================================================");
                log.LogWarning("[Bridge Auto-Sort] Moved BepInEx mod(s) into 'BepInEx\\plugins'.");
                log.LogWarning("Please RESTART the game once so BepInEx loads the moved mod(s)!");
                log.LogWarning("============================================================");
            }

            EnsureMLLoaderFiles(gameRoot, mlRoot, isMonoBuild, log);

            log.LogMessage("===================================================================="); log.LogMessage(" >> BepInEx <-> MelonLoader 0.7.5 Bridge v3.0.1 (GEclipseKnight) <<"); log.LogMessage("====================================================================");
            return true;
        }

        private static void SortFromFolder(string sourceDir, string mlMods, string mlPlugins, string bepPlugins, string fallbackDir, ManualLogSource log, ref bool movedBepInExMod)
        {
            if (!Directory.Exists(sourceDir)) return;

            string[] ignored = { "winhttp.dll", "GameAssembly.dll", "UnityPlayer.dll", "baselib.dll", "version.dll", "dobby.dll" };

            foreach (string file in Directory.GetFiles(sourceDir, "*.dll"))
            {
                string fileName = Path.GetFileName(file);
                bool skip = false;
                for (int i = 0; i < ignored.Length; i++)
                {
                    if (string.Equals(fileName, ignored[i], StringComparison.OrdinalIgnoreCase))
                    {
                        skip = true;
                        break;
                    }
                }
                if (skip) continue;

                string targetDir = DetectTargetDir(file, mlMods, mlPlugins, bepPlugins, fallbackDir, ref movedBepInExMod);
                if (string.IsNullOrEmpty(targetDir)) continue;

                string destFile = Path.Combine(targetDir, fileName);
                try
                {
                    if (File.Exists(destFile))
                        File.Delete(destFile);

                    File.Move(file, destFile);
                    log.LogMessage("[Bridge Auto-Sort] Moved '" + fileName + "' -> '" + targetDir.Replace(Paths.GameRootPath, "").TrimStart('\\', '/') + "'");
                }
                catch (Exception ex)
                {
                    log.LogWarning("[Bridge Auto-Sort] Could not move '" + fileName + "': " + ex.Message);
                }
            }
        }

        private static string DetectTargetDir(string filePath, string mlMods, string mlPlugins, string bepPlugins, string fallbackDir, ref bool movedBepInExMod)
        {
            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                if (ContainsSequence(data, SigMelonPlugin)) return mlPlugins;
                if (ContainsSequence(data, SigMelonMod)) return mlMods;
                if (ContainsSequence(data, SigBepInEx))
                {
                    movedBepInExMod = true;
                    return bepPlugins;
                }
            }
            catch { }

            return fallbackDir;
        }

        private static bool ContainsSequence(byte[] data, byte[] pattern)
        {
            int limit = data.Length - pattern.Length;
            for (int i = 0; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                {
                    if (data[i + j] != pattern[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return true;
            }
            return false;
        }

        private static void PrintGradientBanner(bool isMono)
        {
            // Баннер печатается через LogMessage ниже
        }
        private static void EnsureMLLoaderFiles(string gameRoot, string mlRoot, bool isMono, ManualLogSource log)
        {
            string reqModule = isMono ? "Mono.dll" : "Il2Cpp.dll";
            string smPath = Path.Combine(Path.Combine(Path.Combine(Path.Combine(mlRoot, "MelonLoader"), "Dependencies"), "SupportModules"), reqModule);
            if (File.Exists(smPath)) return;

            log.LogWarning("[Bridge Recovery] Missing MLLoader core files (" + reqModule + ")! Attempting auto-download from GitHub...");
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
                string zipName = isMono
                    ? "BepInEx-MelonLoader-Bridge-v3.0.1-UnityMono-x64.zip"
                    : "BepInEx-MelonLoader-Bridge-v3.0.1-UnityIL2CPP-x64.zip";

                string url = string.Join("/", new[] { "https:/", "github.com", "GEclipseKnight", "BepInEx-MelonLoader-Bridge", "releases", "latest", "download", zipName });
                string tempZip = Path.Combine(Path.GetTempPath(), "ml_bridge_restore_" + Guid.NewGuid().ToString("N") + ".zip");
                string tempDir = Path.Combine(Path.GetTempPath(), "ml_bridge_extract_" + Guid.NewGuid().ToString("N"));

                using (var wc = new System.Net.WebClient())
                {
                    wc.Headers.Add("User-Agent", "BepInEx-MelonLoader-Bridge/3.0.1");
                    wc.DownloadFile(url, tempZip);
                }

                Directory.CreateDirectory(tempDir);
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                object shell = Activator.CreateInstance(shellType);
                object srcZip = shellType.InvokeMember("NameSpace", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { tempZip });
                object dstFolder = shellType.InvokeMember("NameSpace", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { tempDir });
                object items = srcZip.GetType().InvokeMember("Items", System.Reflection.BindingFlags.InvokeMethod, null, srcZip, null);
                dstFolder.GetType().InvokeMember("CopyHere", System.Reflection.BindingFlags.InvokeMethod, null, dstFolder, new object[] { items, 16 });
                string extractedML = Path.Combine(tempDir, "MLLoader");
                if (Directory.Exists(extractedML))
                {
                    CopyDirectoryRecursive(extractedML, mlRoot);
                    log.LogMessage("[Bridge Recovery] Successfully restored 'MLLoader' core files from GitHub!");
                }

                try { File.Delete(tempZip); } catch { }
                try { Directory.Delete(tempDir, true); } catch { }
            }
            catch (Exception ex)
            {
                log.LogError("[Bridge Recovery] Auto-download failed: " + ex.Message + " — please extract the full 'MLLoader' folder manually from the bridge archive!");
            }
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                if (!File.Exists(destFile))
                    File.Copy(file, destFile, false);
            }
            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                CopyDirectoryRecursive(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
            }
        }

        private static void CleanEmptyDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                    Directory.Delete(dir);
            }
            catch { }
        }
    }
}
