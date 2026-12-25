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
                            else if (_hWnd != IntPtr.Zero) { PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero); }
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
            Thread ui = new Thread(OpenNativeWindow);
            ui.SetApartmentState(ApartmentState.STA);
            ui.IsBackground = true;
            ui.Start();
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

            int winH = 260;
            var allMelons = new List<ML.MelonBase>();
            foreach (var p in ML.MelonPlugin.RegisteredMelons) allMelons.Add(p);
            foreach (var m in ML.MelonMod.RegisteredMelons) allMelons.Add(m);
            winH += Math.Max(1, allMelons.Count) * 22;

            var categories = ML.MelonPreferences.Categories;
            foreach (var cat in categories)
            {
                if (cat.Entries == null || cat.Entries.Count == 0) continue;
                winH += 32;
                if (!_collapsedCats.Contains(cat.Identifier)) winH += cat.Entries.Count * 28;
            }
            winH = Math.Min(Math.Max(winH, 320), 680);

            _hWnd = CreateWindowExW(0x00000008, clsName, "BepInEx <-> MelonLoader 0.7.5 Bridge v3.0.1 [F1]", 0x10CF0000, _winX, _winY, 590, winH, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (_hWnd == IntPtr.Zero) { _windowOpen = false; return; }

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
            AddButton(_hWnd, "Open Config File", 293, y, 132, 28, nextId++, hFont, () => OpenNotepad(cfg));
            AddButton(_hWnd, "Open Log", 432, y, 128, 28, nextId++, hFont, () => OpenTarget(Path.Combine(Paths.GameRootPath, "BepInEx", "LogOutput.log")));
            y += 40;

            AddLabel(_hWnd, $"=== Loaded MelonLoader Mods & Plugins ({allMelons.Count}) ===", 16, y, 540, 22, hFont); y += 24;
            if (allMelons.Count == 0) { AddLabel(_hWnd, "No MelonLoader mods loaded yet. Drop .dll mods into MLLoader\\Mods.", 22, y, 530, 20, hFont); y += 22; }
            else { foreach (var m in allMelons) { AddLabel(_hWnd, $"• {m.Info.Name} v{m.Info.Version} by {m.Info.Author}", 22, y, 530, 20, hFont); y += 21; } }
            y += 12;
            AddLabel(_hWnd, $"=== Mod Settings / MelonPreferences ({categories.Count}) ===", 16, y, 540, 22, hFont); y += 26;
            foreach (var cat in categories)
            {
                if (cat.Entries == null || cat.Entries.Count == 0) continue;
                bool isCollapsed = _collapsedCats.Contains(cat.Identifier);
                string catId = cat.Identifier;
                AddButton(_hWnd, $"{(isCollapsed ? "[+]" : "[-]")}  {cat.DisplayName ?? cat.Identifier} ({cat.Entries.Count})", 16, y, 544, 26, nextId++, hFont, () =>
                {
                    if (_collapsedCats.Contains(catId)) _collapsedCats.Remove(catId); else _collapsedCats.Add(catId);
                    if (GetWindowRect(_hWnd, out RECT rc2)) { _winX = rc2.L; _winY = rc2.T; }
                    PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
                    Thread.Sleep(80);
                    _windowOpen = true;
                    StartUiThread();
                });
                y += 30;
                if (isCollapsed) continue;

                foreach (var entry in cat.Entries)
                {
                    string label = entry.DisplayName ?? entry.Identifier;
                    object val = entry.BoxedValue;
                    if (val is bool bVal)
                    {
                        IntPtr chk = CreateWindowExW(0, "BUTTON", label, 0x50010003, 26, y, 510, 22, _hWnd, (IntPtr)(nextId++), IntPtr.Zero, IntPtr.Zero);
                        SendMessageW(chk, 0x0030, hFont, (IntPtr)1);
                        SendMessageW(chk, 0x00F1, (IntPtr)(bVal ? 1 : 0), IntPtr.Zero);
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

            y += 14;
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
            });
            AddButton(_hWnd, "Report Bug (GitHub)", 196, y, 190, 30, nextId++, hFont, () =>
                OpenTarget(string.Join("/", new[] { "https:/", "github.com", "GEclipseKnight", "BepInEx-MelonLoader-Bridge", "issues" })));
            AddButton(_hWnd, "Close [F1]", 396, y, 164, 30, nextId++, hFont, () => PostMessageW(_hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero));

            ShowWindow(_hWnd, 5); UpdateWindow(_hWnd);
            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0)) { TranslateMessage(ref msg); DispatchMessageW(ref msg); }
            _hWnd = IntPtr.Zero;
            _windowOpen = false;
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
