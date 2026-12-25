using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;

namespace BepInEx.MelonLoader.Loader.UnityMono
{
    internal static class BridgeDiagnostics
    {
        public static bool RunChecksAndSort(ManualLogSource log, bool isMonoBuild)
        {
            string gameRoot = BepInEx.Paths.GameRootPath;
            string mlRoot = Path.Combine(gameRoot, "MLLoader");
            mlRoot = Path.Combine(gameRoot, "MLLoader");
            isMonoBuild = typeof(BridgeDiagnostics).Namespace.Contains("UnityMono");
            PrintGradientBanner(log);

            bool hasGameAssembly = File.Exists(Path.Combine(gameRoot, "GameAssembly.dll"));
            bool hasMonoDir = Directory.Exists(Path.Combine(gameRoot, "MonoBleedingEdge")) || Directory.Exists(Path.Combine(gameRoot, "Mono"));

            if (isMonoBuild && hasGameAssembly && !hasMonoDir)
            {
                log.LogError("======================================================================");
                log.LogError("[Bridge Error] WRONG BRIDGE VERSION DETECTED!");
                log.LogError("This game uses Unity IL2CPP (GameAssembly.dll found), but you installed the UnityMono bridge.");
                log.LogError("Please download 'BepInEx-MelonLoader-Bridge-v3.0.1-UnityIL2CPP-x64.zip' instead!");
                log.LogError("======================================================================");
                return false;
            }

            if (!isMonoBuild && !hasGameAssembly && hasMonoDir)
            {
                log.LogError("======================================================================");
                log.LogError("[Bridge Error] WRONG BRIDGE VERSION DETECTED!");
                log.LogError("This game uses Unity Mono (MonoBleedingEdge found), but you installed the UnityIL2CPP bridge.");
                log.LogError("Please download 'BepInEx-MelonLoader-Bridge-v3.0.1-UnityMono-x64.zip' instead!");
                log.LogError("======================================================================");
                return false;
            }

            string mlMods = Path.Combine(mlRoot, "Mods");
            string mlPlugins = Path.Combine(mlRoot, "Plugins");
            string mlUserLibs = Path.Combine(mlRoot, "UserLibs");
            string bepPlugins = Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins");

            Directory.CreateDirectory(mlMods);
            Directory.CreateDirectory(mlPlugins);
            Directory.CreateDirectory(mlUserLibs);
            Directory.CreateDirectory(bepPlugins);

            if (File.Exists(Path.Combine(gameRoot, "version.dll")) || File.Exists(Path.Combine(gameRoot, "dobby.dll")))
                log.LogWarning("[Bridge Warning] Legacy MelonLoader proxy files (version.dll / dobby.dll) detected in game root! Remove them to prevent conflicts.");

            if (Directory.Exists(Path.Combine(gameRoot, "MelonLoader")))
                log.LogWarning("[Bridge Warning] Old 'MelonLoader' folder detected in game root! This bridge uses 'MLLoader' instead.");

            bool movedBepInExMod = false;
            SortFromFolder(gameRoot, mlMods, mlPlugins, bepPlugins, null, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "Mods"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "Mod"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(mlRoot, "Mod"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "мод"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "моды"), mlMods, mlPlugins, bepPlugins, mlMods, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "плагины"), mlMods, mlPlugins, bepPlugins, mlPlugins, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "Plugins"), mlMods, mlPlugins, bepPlugins, mlPlugins, log, ref movedBepInExMod);
            SortFromFolder(Path.Combine(gameRoot, "UserLibs"), mlMods, mlPlugins, bepPlugins, mlUserLibs, log, ref movedBepInExMod);
            SortFromFolder(bepPlugins, mlMods, mlPlugins, bepPlugins, null, log, ref movedBepInExMod);
            SortFromFolder(mlMods, mlMods, mlPlugins, bepPlugins, null, log, ref movedBepInExMod);
            SortFromFolder(mlPlugins, mlMods, mlPlugins, bepPlugins, null, log, ref movedBepInExMod);

            CleanEmptyDir(Path.Combine(gameRoot, "Mods"));
            CleanEmptyDir(Path.Combine(gameRoot, "Mod"));
            CleanEmptyDir(Path.Combine(mlRoot, "Mod"));
            CleanEmptyDir(Path.Combine(gameRoot, "мод"));
            CleanEmptyDir(Path.Combine(gameRoot, "моды"));
            CleanEmptyDir(Path.Combine(gameRoot, "плагины"));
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
                try
                {
                    var mgr = BepInEx.Bootstrap.Chainloader.ManagerObject;
                    if (mgr != null)
                    {
                        foreach (string dllPath in Directory.GetFiles(bepPlugins, "*.dll"))
                        {
                            try
                            {
                                Assembly asm = Assembly.LoadFrom(dllPath);
                                foreach (Type t in asm.GetTypes())
                                {
                                    if (t.IsAbstract || !typeof(BepInEx.BaseUnityPlugin).IsAssignableFrom(t)) continue;
                                    var attr = (BepInEx.BepInPlugin)Attribute.GetCustomAttribute(t, typeof(BepInEx.BepInPlugin));
                                    if (attr == null || BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(attr.GUID)) continue;

                                    var comp = mgr.AddComponent(t);
                                    var info = new BepInEx.PluginInfo();
                                    typeof(BepInEx.PluginInfo).GetProperty("Metadata")?.SetValue(info, attr, null);
                                    typeof(BepInEx.PluginInfo).GetProperty("Location")?.SetValue(info, dllPath, null); typeof(BepInEx.PluginInfo).GetProperty("Instance")?.SetValue(info, comp, null);
                                    BepInEx.Bootstrap.Chainloader.PluginInfos[attr.GUID] = info;
                                    log.LogMessage("[Bridge Hot-Load] Instantly loaded moved BepInEx plugin: " + attr.Name + " v" + attr.Version);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

                        // Проверка совместимости плагинов в BepInEx\plugins с текущим движком (Mono vs IL2CPP)
            if (Directory.Exists(bepPlugins))
            {
                foreach (string bFile in Directory.GetFiles(bepPlugins, "*.dll"))
                {
                    try
                    {
                        string bName = Path.GetFileName(bFile);
                        string ascii = Encoding.ASCII.GetString(File.ReadAllBytes(bFile));
                        if (!isMonoBuild && ascii.Contains("BaseUnityPlugin") && !ascii.Contains("BasePlugin"))
                            log.LogWarning("[Bridge Warning] '" + bName + "' is a BepInEx 5 (Unity Mono) plugin and cannot load in a Unity IL2CPP game!");
                        else if (isMonoBuild && ascii.Contains("BepInEx.Unity.IL2CPP"))
                            log.LogWarning("[Bridge Warning] '" + bName + "' is a BepInEx 6 (Unity IL2CPP) plugin and cannot load in a Unity Mono game!");
                    }
                    catch { }
                }
            }
            EnsureMLLoaderFiles(gameRoot, mlRoot, isMonoBuild, log);
            return true;
        }

        private static void PrintGradientBanner(ManualLogSource log)
        {
            log.LogMessage("======================================================================");
            log.LogMessage("  >> BepInEx <-> MelonLoader 0.7.5 Bridge v3.0.1 (GEclipseKnight) <<  ");
            log.LogMessage("======================================================================");
        }

        private static void EnsureMLLoaderFiles(string gameRoot, string mlRoot, bool isMono, ManualLogSource log)
        {
            string reqModule = isMono ? "Mono.dll" : "Il2Cpp.dll";
            string smPath = Path.Combine(Path.Combine(Path.Combine(Path.Combine(mlRoot, "MelonLoader"), "Dependencies"), "SupportModules"), reqModule);
            string pluginDir = Path.Combine(Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins"), "MelonLoader");
            string coreDll = Path.Combine(pluginDir, "MelonLoader.dll"); string depDll = Path.Combine(pluginDir, isMono ? "AssetRipper.Primitives.dll" : "Il2CppInterop.Runtime.dll");
            if (File.Exists(smPath) && File.Exists(coreDll) && File.Exists(depDll)) return;

            log.LogWarning("[Bridge Recovery] Missing MLLoader core files (" + reqModule + ")! Downloading from GitHub...");
            try
            {
                string zipName = isMono ? "BepInEx-MelonLoader-Bridge-v3.0.1-UnityMono-x64.zip" : "BepInEx-MelonLoader-Bridge-v3.0.1-UnityIL2CPP-x64.zip";
                string url = string.Join("/", new[] { "https:/", "github.com", "GEclipseKnight", "BepInEx-MelonLoader-Bridge", "releases", "latest", "download", zipName });
                string tempZip = Path.Combine(Path.GetTempPath(), "ml_bridge_restore_" + Guid.NewGuid().ToString("N") + ".zip");
                string tempDir = Path.Combine(Path.GetTempPath(), "ml_bridge_extract_" + Guid.NewGuid().ToString("N"));
                long expectedBytes = isMono ? 12000000L : 57000000L;

                string psCmd = "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; (New-Object Net.WebClient).DownloadFile('" + url + "', '" + tempZip.Replace("'", "''") + "')";
                var psi = new ProcessStartInfo { FileName = "powershell.exe", Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"" + psCmd + "\"", UseShellExecute = false, CreateNoWindow = true };

                using (var proc = Process.Start(psi))
                {
                    int lastBucket = -1;
                    while (!proc.WaitForExit(350))
                    {
                        if (File.Exists(tempZip))
                        {
                            long cur = new FileInfo(tempZip).Length;
                            int pct = (int)Math.Min(95L, (cur * 100L) / expectedBytes);
                            int bucket = pct / 20;
                            if (bucket > lastBucket)
                            {
                                lastBucket = bucket;
                                int bars = pct / 10;
                                log.LogMessage(string.Format("[Bridge Recovery] Downloading: [{0}] {1}% ({2:0.0} MB)", new string('#', bars) + new string('-', 10 - bars), pct, cur / 1048576.0));
                            }
                        }
                    }
                    if (proc.ExitCode != 0 || !File.Exists(tempZip) || new FileInfo(tempZip).Length < 100000)
                        throw new Exception("GitHub download returned exit code " + proc.ExitCode);
                }

                double finalMb = new FileInfo(tempZip).Length / 1048576.0;
                log.LogMessage(string.Format("[Bridge Recovery] Downloading: [##########] 100% ({0:0.0} MB) - Extracting...", finalMb));

                Directory.CreateDirectory(tempDir);
                string exCmd = "Expand-Archive -LiteralPath '" + tempZip.Replace("'", "''") + "' -DestinationPath '" + tempDir.Replace("'", "''") + "' -Force";
                var exPsi = new ProcessStartInfo { FileName = "powershell.exe", Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"" + exCmd + "\"", UseShellExecute = false, CreateNoWindow = true };
                using (var exProc = Process.Start(exPsi)) { exProc.WaitForExit(); }

                string extractedML = Path.Combine(tempDir, "MLLoader");
                if (Directory.Exists(extractedML)) CopyDirectoryRecursive(extractedML, mlRoot);

                string extPlugins = Path.Combine(Path.Combine(Path.Combine(tempDir, "BepInEx"), "plugins"), "MelonLoader");
                if (Directory.Exists(extPlugins)) CopyDirectoryRecursive(extPlugins, pluginDir);

                log.LogMessage("[Bridge Recovery] Successfully restored 'MLLoader' core files from GitHub!");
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
                if (!File.Exists(destFile)) File.Copy(file, destFile, false);
            }
            foreach (string subDir in Directory.GetDirectories(sourceDir))
                CopyDirectoryRecursive(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
        }

        private static void SortFromFolder(string sourceDir, string mlMods, string mlPlugins, string bepPlugins, string fallbackDir, ManualLogSource log, ref bool movedBepInExMod)
        {
            if (!Directory.Exists(sourceDir)) return;

            string[] ignored = { "winhttp.dll", "GameAssembly.dll", "UnityPlayer.dll", "baselib.dll", "version.dll", "dobby.dll" };
            string fullSrc = Path.GetFullPath(sourceDir).TrimEnd((char)92);

            foreach (string file in Directory.GetFiles(sourceDir, "*.dll"))
            {
                string fileName = Path.GetFileName(file);
                bool isIgnored = false;
                for (int i = 0; i < ignored.Length; i++)
                    if (string.Equals(fileName, ignored[i], StringComparison.OrdinalIgnoreCase)) { isIgnored = true; break; }
                if (isIgnored) continue;

                string targetDir = fallbackDir;
                try
                {
                    byte[] raw = File.ReadAllBytes(file);
                    string ascii = Encoding.ASCII.GetString(raw);
                    if (ascii.Contains("MelonPluginInfo") || ascii.Contains("MelonPlugin")) targetDir = mlPlugins;
                    else if (ascii.Contains("MelonInfo") || ascii.Contains("MelonMod")) targetDir = mlMods;
                    else if (ascii.Contains("BepInPlugin") || ascii.Contains("BaseUnityPlugin")) targetDir = bepPlugins;
                }
                catch { }

                if (string.IsNullOrEmpty(targetDir)) continue;

                string fullDst = Path.GetFullPath(targetDir).TrimEnd((char)92);
                if (string.Equals(fullSrc, fullDst, StringComparison.OrdinalIgnoreCase)) continue;

                try
                {
                    Directory.CreateDirectory(targetDir);
                    string dest = Path.Combine(targetDir, fileName);
                    if (File.Exists(dest))
                    {
                        log.LogWarning("[Bridge Auto-Sort] Skipped '" + fileName + "' (already exists in destination, keeping original safely).");
                        continue;
                    }
                    File.Move(file, dest);
                    string shortTarget = targetDir.Replace(Path.GetDirectoryName(mlMods) + (char)92, "").Replace(Path.GetDirectoryName(Path.GetDirectoryName(bepPlugins)) + (char)92, "");
                    log.LogMessage("[Bridge Auto-Sort] Moved '" + fileName + "' -> '" + shortTarget + "'");
                    if (string.Equals(fullDst, Path.GetFullPath(bepPlugins).TrimEnd((char)92), StringComparison.OrdinalIgnoreCase))
                        movedBepInExMod = true;
                }
                catch (Exception ex)
                {
                    log.LogWarning("[Bridge Auto-Sort] Could not move '" + fileName + "': " + ex.Message);
                }
            }
        }

        private static void CleanEmptyDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir) && Directory.GetFiles(dir).Length == 0 && Directory.GetDirectories(dir).Length == 0)
                    Directory.Delete(dir, false);
            }
            catch { }
        }
    }
}

