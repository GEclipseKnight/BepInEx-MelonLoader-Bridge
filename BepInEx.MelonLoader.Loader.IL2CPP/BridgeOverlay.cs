using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BepInEx;
using ML = MelonLoader;

namespace BepInEx.MelonLoader.Loader.IL2CPP
{
    internal static class BridgeOverlay
    {
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint st, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr lp);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int n);
        [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr h, IntPtr rect, bool erase);
        [DllImport("user32.dll")] private static extern IntPtr SetClassLongPtrW(IntPtr h, int idx, IntPtr val);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMessageW(out MSG msg, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DispatchMessageW(ref MSG msg);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassW(ref WNDCLASS wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateFontW(int h, int w, int e, int o, int wt, uint it, uint ul, uint st, uint cs, uint op, uint cp, uint q, uint p, string f);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint color);
        [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr hdc, uint color);

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WNDCLASS { public uint style; public WndProcDelegate lpfnWndProc; public int cbClsExtra; public int cbWndExtra; public IntPtr hInstance; public IntPtr hIcon; public IntPtr hCursor; public IntPtr hbrBackground; public string lpszMenuName; public string lpszClassName; }
        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static bool _started;
        private static volatile bool _windowOpen;
        private static volatile bool _reopenRequested;
        private static IntPtr _hWnd;
        private static WndProcDelegate _wndProc;
        private static int _winX = 120, _winY = 100;
        private static int _ilColorIdx = 0;
        private static IntPtr _bgBrush = IntPtr.Zero;
        private static readonly uint[] _winColors = { 0x0026221E, 0x00F5F3F0, 0x006E3818, 0x00662046, 0x003A5218, 0x00221C66, 0x00184260 };
        private static readonly string[] _colorNames = { "Dark", "White", "Blue", "Purple", "Green", "Red", "Gold" };
        private static readonly Dictionary<int, Action> _buttonActions = new Dictionary<int, Action>();
        private static readonly List<Action> _saveActions = new List<Action>();
        private static readonly HashSet<string> _collapsedCats = new HashSet<string>();
        private static bool _ilModsCollapsed = true;
        private static bool _ilAutoCollapsed = false;

        public static void StartHotkeyListener()
        {
            if (_started) return;
            _started = true;
            LoadIlColor();
            SyncFromDisk(Path.Combine(Paths.GameRootPath, "MLLoader", "UserData", "MelonPreferences.cfg"));

            Thread t = new Thread(() =>
            {
                bool f1WasDown = false;
                while (true)
                {
                    try
                    {
                        bool f1Down = (GetAsyncKeyState(0x70) & 0x8000) != 0;
                        if (f1Down && !f1WasDown)
                        {
                            if (!_windowOpen) { _windowOpen = true; StartUiThread(); }
                            else if (_hWnd != IntPtr.Zero) { _reopenRequested = false; PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero); }
                        }
                        f1WasDown = f1Down;
                    }
                    catch { }
                    Thread.Sleep(60);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private static void StartUiThread()
        {
            Thread ui = new Thread(() =>
            {
                do
                {
                    _reopenRequested = false;
                    OpenNativeWindow();
                } while (_reopenRequested);
                _windowOpen = false;
            });
            ui.SetApartmentState(ApartmentState.STA);
            ui.IsBackground = true;
            ui.Start();
        }

        private static void TriggerRebuild()
        {
            if (_hWnd != IntPtr.Zero)
            {
                if (GetWindowRect(_hWnd, out RECT rc)) { _winX = rc.L; _winY = rc.T; }
                _reopenRequested = true;
                PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            }
        }
        private static void OpenNativeWindow()
        {
            _buttonActions.Clear();
            _saveActions.Clear();
            string cfg = Path.Combine(Paths.GameRootPath, "MLLoader", "UserData", "MelonPreferences.cfg");
            SyncFromDisk(cfg);

            string clsName = "MLBridgeOverlay_" + Guid.NewGuid().ToString("N");
            _wndProc = WindowProc;
            _bgBrush = CreateSolidBrush(_winColors[_ilColorIdx % _winColors.Length]);
            WNDCLASS wc = new WNDCLASS { lpfnWndProc = _wndProc, hbrBackground = _bgBrush, lpszClassName = clsName };
            RegisterClassW(ref wc);

            var allMelons = new List<ML.MelonBase>();
            foreach (var p in ML.MelonPlugin.RegisteredMelons) allMelons.Add(p);
            foreach (var m in ML.MelonMod.RegisteredMelons) allMelons.Add(m);

            var userBepPlugins = new List<BepInEx.PluginInfo>();
            foreach (var kv in BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins)
            {
                string name = kv.Value.Metadata.Name ?? "";
                if (kv.Key.IndexOf("MelonLoader", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("MelonLoader", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                userBepPlugins.Add(kv.Value);
            }
            int totalMods = allMelons.Count + userBepPlugins.Count;

            var categories = ML.MelonPreferences.Categories;
            int bepCfgCount = 0;
            foreach (var bp in userBepPlugins)
            {
                var plug = bp.Instance as BepInEx.Unity.IL2CPP.BasePlugin;
                if (plug != null && plug.Config != null && plug.Config.Count > 0) bepCfgCount++;
            }

            if (!_ilAutoCollapsed && (categories.Count + bepCfgCount) > 5)
            {
                foreach (var c in categories) _collapsedCats.Add(c.Identifier);
                foreach (var bp in userBepPlugins) _collapsedCats.Add("bep_" + bp.Metadata.GUID);
                _ilAutoCollapsed = true;
            }

            int winH = 245;
            if (!_ilModsCollapsed) winH += Math.Max(1, totalMods) * 22 + 8;
            foreach (var cat in categories)
            {
                if (cat.Entries == null || cat.Entries.Count == 0) continue;
                winH += 32;
                if (!_collapsedCats.Contains(cat.Identifier)) winH += cat.Entries.Count * 28;
            }
            foreach (var bp in userBepPlugins)
            {
                var plug = bp.Instance as BepInEx.Unity.IL2CPP.BasePlugin;
                if (plug == null || plug.Config == null || plug.Config.Count == 0) continue;
                winH += 32;
                if (!_collapsedCats.Contains("bep_" + bp.Metadata.GUID)) winH += plug.Config.Count * 28;
            }
            winH = Math.Min(Math.Max(winH, 270), 760);

            _hWnd = CreateWindowExW(0x00000008, clsName, "BepInEx <-> MelonLoader 0.7.5 Bridge v3.0.1 [F1]", 0x10CF0000, _winX, _winY, 590, winH, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (_hWnd == IntPtr.Zero) return;

            IntPtr hFont = CreateFontW(-14, 0, 0, 0, 500, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
            int y = 14, nextId = 100;

            AddLabel(_hWnd, "Backend: Unity IL2CPP (x64)  |  By GEclipseKnight", 16, y + 3, 390, 22, hFont);
            AddButton(_hWnd, $"Theme: {_colorNames[_ilColorIdx % _colorNames.Length]}", 420, y, 140, 26, nextId++, hFont, () =>
            {
                _ilColorIdx = (_ilColorIdx + 1) % _winColors.Length;
                _bgBrush = CreateSolidBrush(_winColors[_ilColorIdx]);
                SetClassLongPtrW(_hWnd, -10, _bgBrush);
                SaveIlColor();
                InvalidateRect(_hWnd, IntPtr.Zero, true);
            });
            y += 34;

            AddButton(_hWnd, "Open MLLoader\\Mods", 16, y, 145, 28, nextId++, hFont, () => OpenTarget(Path.Combine(Paths.GameRootPath, "MLLoader", "Mods")));
            AddButton(_hWnd, "Open BepInEx", 168, y, 118, 28, nextId++, hFont, () => OpenTarget(Path.Combine(Paths.GameRootPath, "BepInEx", "plugins")));
            AddButton(_hWnd, "Melon Cfg", 293, y, 76, 28, nextId++, hFont, () => OpenNotepad(cfg));
            AddButton(_hWnd, "Bep Cfg", 373, y, 68, 28, nextId++, hFont, () => { string bc = Path.Combine(Paths.GameRootPath, "BepInEx", "config"); Directory.CreateDirectory(bc); OpenTarget(bc); });
            AddButton(_hWnd, "Open Log", 445, y, 115, 28, nextId++, hFont, () => OpenTarget(Path.Combine(Paths.GameRootPath, "BepInEx", "LogOutput.log")));
            y += 38;

            AddButton(_hWnd, $"{(_ilModsCollapsed ? "[+]" : "[-]")}  Loaded Mods & Plugins ({totalMods})  [Melon: {allMelons.Count} | BepInEx: {userBepPlugins.Count}]", 16, y, 544, 26, nextId++, hFont, () =>
            {
                _ilModsCollapsed = !_ilModsCollapsed;
                TriggerRebuild();
            });
            y += 30;
            if (!_ilModsCollapsed)
            {
                if (totalMods == 0) { AddLabel(_hWnd, "No user mods loaded yet. Drop .dll mods into MLLoader\\Mods or BepInEx\\plugins.", 22, y, 530, 20, hFont); y += 22; }
                else
                {
                    foreach (var m in allMelons) { AddLabel(_hWnd, $"• [Melon] {m.Info.Name} v{m.Info.Version}", 22, y, 530, 20, hFont); y += 21; }
                    foreach (var bp in userBepPlugins) { AddLabel(_hWnd, $"• [BepInEx] {bp.Metadata.Name}", 22, y, 530, 20, hFont); y += 21; }
                }
                y += 6;
            }

            y += 6;
            AddLabel(_hWnd, $"=== Mod Settings ({categories.Count + bepCfgCount}) ===", 16, y, 540, 22, hFont); y += 26;
            foreach (var cat in categories)
            {
                if (cat.Entries == null || cat.Entries.Count == 0) continue;
                bool isCollapsed = _collapsedCats.Contains(cat.Identifier);
                string catId = cat.Identifier;
                AddButton(_hWnd, $"{(isCollapsed ? "[+]" : "[-]")}  {cat.DisplayName ?? cat.Identifier} ({cat.Entries.Count})", 16, y, 544, 26, nextId++, hFont, () =>
                {
                    if (_collapsedCats.Contains(catId)) _collapsedCats.Remove(catId); else _collapsedCats.Add(catId);
                    TriggerRebuild();
                });
                y += 30;
                if (isCollapsed) continue;

                foreach (var entry in cat.Entries)
                {
                    string label = entry.DisplayName ?? entry.Identifier;
                    object val = entry.BoxedValue;
                    if (val is bool bVal)
                    {
                        IntPtr chk = CreateWindowExW(0, "BUTTON", "", 0x50010003, 26, y + 2, 18, 18, _hWnd, (IntPtr)(nextId++), IntPtr.Zero, IntPtr.Zero);
                        SendMessageW(chk, 0x00F1, (IntPtr)(bVal ? 1 : 0), IntPtr.Zero);
                        AddLabel(_hWnd, label, 50, y + 2, 480, 20, hFont);
                        var ce = entry;
                        _saveActions.Add(() => { ce.BoxedValue = ((int)SendMessageW(chk, 0x00F0, IntPtr.Zero, IntPtr.Zero) == 1); });
                        y += 26;
                    }
                    else if (val != null)
                    {
                        AddLabel(_hWnd, label + ":", 26, y + 3, 230, 20, hFont);
                        uint editStyle = (val is int || val is long || val is float || val is double || val is decimal) ? 0x50012080u : 0x50010080u;
                        IntPtr edit = CreateWindowExW(0x00000200, "EDIT", Convert.ToString(val, CultureInfo.InvariantCulture), editStyle, 265, y, 270, 24, _hWnd, (IntPtr)(nextId++), IntPtr.Zero, IntPtr.Zero);
                        SendMessageW(edit, 0x0030, hFont, (IntPtr)1);
                        var ce = entry; Type tt = val.GetType();
                        _saveActions.Add(() => { var sb = new StringBuilder(256); GetWindowTextW(edit, sb, sb.Capacity); try { string s = sb.ToString(); ce.BoxedValue = tt.IsEnum ? Enum.Parse(tt, s, true) : (tt == typeof(float) || tt == typeof(double) || tt == typeof(decimal)) ? Convert.ChangeType(s.Replace(',', '.'), tt, CultureInfo.InvariantCulture) : Convert.ChangeType(s, tt, CultureInfo.InvariantCulture); } catch { } });
                        y += 28;
                    }
                }
            }
            foreach (var bp in userBepPlugins)
            {
                var plug = bp.Instance as BepInEx.Unity.IL2CPP.BasePlugin;
                if (plug == null || plug.Config == null || plug.Config.Count == 0) continue;
                string catKey = "bep_" + bp.Metadata.GUID;
                bool isCollapsed = _collapsedCats.Contains(catKey);
                AddButton(_hWnd, $"{(isCollapsed ? "[+]" : "[-]")}  [BepInEx] {bp.Metadata.Name} ({plug.Config.Count})", 16, y, 544, 26, nextId++, hFont, () =>
                {
                    if (_collapsedCats.Contains(catKey)) _collapsedCats.Remove(catKey); else _collapsedCats.Add(catKey);
                    TriggerRebuild();
                });
                y += 30;
                if (isCollapsed) continue;

                foreach (var pair in plug.Config)
                {
                    string label = pair.Key.Key;
                    var entry = pair.Value;
                    object val = entry.BoxedValue;
                    if (val is bool bVal)
                    {
                        IntPtr chk = CreateWindowExW(0, "BUTTON", "", 0x50010003, 26, y + 2, 18, 18, _hWnd, (IntPtr)(nextId++), IntPtr.Zero, IntPtr.Zero);
                        SendMessageW(chk, 0x00F1, (IntPtr)(bVal ? 1 : 0), IntPtr.Zero);
                        AddLabel(_hWnd, label, 50, y + 2, 480, 20, hFont);
                        var ce = entry;
                        _saveActions.Add(() => { ce.BoxedValue = ((int)SendMessageW(chk, 0x00F0, IntPtr.Zero, IntPtr.Zero) == 1); });
                        y += 26;
                    }
                    else if (val != null)
                    {
                        AddLabel(_hWnd, label + ":", 26, y + 3, 230, 20, hFont);
                        uint editStyle = (val is int || val is long || val is float || val is double || val is decimal) ? 0x50012080u : 0x50010080u;
                        IntPtr edit = CreateWindowExW(0x00000200, "EDIT", Convert.ToString(val, CultureInfo.InvariantCulture), editStyle, 265, y, 270, 24, _hWnd, (IntPtr)(nextId++), IntPtr.Zero, IntPtr.Zero);
                        SendMessageW(edit, 0x0030, hFont, (IntPtr)1);
                        var ce = entry; Type tt = entry.SettingType;
                        _saveActions.Add(() => { var sb = new StringBuilder(256); GetWindowTextW(edit, sb, sb.Capacity); try { string s = sb.ToString(); ce.BoxedValue = tt.IsEnum ? Enum.Parse(tt, s, true) : (tt == typeof(float) || tt == typeof(double) || tt == typeof(decimal)) ? Convert.ChangeType(s.Replace(',', '.'), tt, CultureInfo.InvariantCulture) : Convert.ChangeType(s, tt, CultureInfo.InvariantCulture); } catch { } });
                        y += 28;
                    }
                }
            }

            y += 12;
            AddButton(_hWnd, "Save Settings", 16, y, 170, 30, nextId++, hFont, () =>
            {
                foreach (var act in _saveActions) act();
                Directory.CreateDirectory(Path.GetDirectoryName(cfg));
                var lines = new List<string>();
                foreach (var c in ML.MelonPreferences.Categories)
                {
                    if (c.Entries == null || c.Entries.Count == 0) continue;
                    lines.Add("[" + c.Identifier + "]");
                    foreach (var e in c.Entries)
                    {
                        object v = e.BoxedValue;
                        if (v is bool b) lines.Add(e.Identifier + " = " + (b ? "true" : "false"));
                        else if (v is string s) lines.Add(e.Identifier + " = \"" + s.Replace("\"", "\\\"") + "\"");
                        else if (v != null) lines.Add(e.Identifier + " = " + Convert.ToString(v, CultureInfo.InvariantCulture));
                    }
                    lines.Add("");
                }
                File.WriteAllLines(cfg, lines);
                foreach (var bp in userBepPlugins) { try { (bp.Instance as BepInEx.Unity.IL2CPP.BasePlugin)?.Config?.Save(); } catch { } }
            });
            AddButton(_hWnd, "Report Bug (GitHub)", 196, y, 190, 30, nextId++, hFont, () =>
                OpenTarget(string.Join("/", new[] { "https:/", "github.com", "GEclipseKnight", "BepInEx-MelonLoader-Bridge", "issues" })));
            AddButton(_hWnd, "Close [F1]", 396, y, 164, 30, nextId++, hFont, () => { _reopenRequested = false; PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero); });

            ShowWindow(_hWnd, 5); UpdateWindow(_hWnd);
            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0)) { TranslateMessage(ref msg); DispatchMessageW(ref msg); }
            _hWnd = IntPtr.Zero;
        }
        private static void SyncFromDisk(string cfgPath) { if (!File.Exists(cfgPath)) return; try { string cur = null; foreach (string raw in File.ReadAllLines(cfgPath)) { string l = raw.Trim(); if (l.StartsWith("#")) continue; if (l.StartsWith("[") && l.EndsWith("]")) { cur = l.Substring(1, l.Length - 2); continue; } int eq = l.IndexOf('='); if (cur != null && eq > 0) { string k = l.Substring(0, eq).Trim(), v = l.Substring(eq + 1).Trim().Trim('"'); var e = ML.MelonPreferences.GetCategory(cur)?.GetEntry(k); if (e != null && e.BoxedValue != null) { Type t = e.BoxedValue.GetType(); e.BoxedValue = t.IsEnum ? Enum.Parse(t, v, true) : (t == typeof(float) || t == typeof(double) || t == typeof(decimal)) ? Convert.ChangeType(v.Replace(',', '.'), t, CultureInfo.InvariantCulture) : Convert.ChangeType(v, t, CultureInfo.InvariantCulture); } } } } catch { } }
        private static void SaveIlColor() { try { string f = Path.Combine(Paths.GameRootPath, "MLLoader", "UserData", "BridgeOverlay.cfg"); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, "Color=" + _ilColorIdx); } catch { } }
        private static void LoadIlColor() { try { string f = Path.Combine(Paths.GameRootPath, "MLLoader", "UserData", "BridgeOverlay.cfg"); if (File.Exists(f)) foreach (var l in File.ReadAllLines(f)) if (l.StartsWith("Color=")) int.TryParse(l.Substring(6), out _ilColorIdx); } catch { } }
        private static void AddLabel(IntPtr p, string t, int x, int y, int w, int h, IntPtr f) { IntPtr c = CreateWindowExW(0, "STATIC", t, 0x50000000, x, y, w, h, p, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); SendMessageW(c, 0x0030, f, (IntPtr)1); }
        private static void AddButton(IntPtr p, string t, int x, int y, int w, int h, int id, IntPtr f, Action click) { IntPtr b = CreateWindowExW(0, "BUTTON", t, 0x50010000, x, y, w, h, p, (IntPtr)id, IntPtr.Zero, IntPtr.Zero); SendMessageW(b, 0x0030, f, (IntPtr)1); _buttonActions[id] = click; }
        private static IntPtr WindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l) { if (msg == 0x0138 || msg == 0x0133) { SetBkMode(w, 1); SetTextColor(w, (_ilColorIdx == 1) ? 0x00111111u : 0x00FFFFFFu); return _bgBrush; } if (msg == 0x0111 && _buttonActions.TryGetValue((int)(w.ToInt64() & 0xFFFF), out Action a)) a(); else if (msg == 0x0002) PostQuitMessage(0); return DefWindowProcW(h, msg, w, l); }
        private static void OpenNotepad(string fp) { try { if (!File.Exists(fp)) { Directory.CreateDirectory(Path.GetDirectoryName(fp)); File.WriteAllText(fp, ""); } Process.Start(new ProcessStartInfo { FileName = "notepad.exe", Arguments = "\"" + fp + "\"", UseShellExecute = true }); } catch { } }
        private static void OpenTarget(string t) { try { Process.Start(new ProcessStartInfo { FileName = t, UseShellExecute = true }); } catch { } }
    }
}
