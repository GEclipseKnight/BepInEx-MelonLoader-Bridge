using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;
using ML = MelonLoader;

namespace BepInEx.MelonLoader.Loader.UnityMono
{
    public class BridgeOverlay : MonoBehaviour
    {
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint); [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X; public int Y; } [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private bool _visible;
        private bool _keyWasDown;
        private bool _showThemePanel;
        private bool _waitingForKey;
        private bool _resizing;
        private Vector2 _resizeStartMouse;
        private Vector2 _resizeStartSize;

        private Rect _windowRect = new Rect(30, 30, 590, 520);
        private Vector2 _scroll;
        private string _statusMsg = "";
        private string _searchQuery = "";
        private bool _modsCollapsed = true;
        private bool _autoCollapsedApplied = false;
        private readonly HashSet<string> _collapsedCats = new HashSet<string>();
        private readonly Dictionary<string, string> _textBuffers = new Dictionary<string, string>();
        private readonly Dictionary<string, bool> _boolBuffers = new Dictionary<string, bool>();
        private bool _loadedFromDisk;
        private Texture2D _solidBgTex;
        private Texture2D _clearTex;
        private Texture2D _glassTex;
        private int _styleIdx = 0;

        private int _hotkeyVk = 0x70;
        private string _hotkeyName = "F1";
        private int _colorIdx = 0;
        private float _alpha = 0.95f;

        private static readonly Color[] Palette = {
            new Color(0.14f, 0.15f, 0.18f), // Dark
            new Color(0.92f, 0.93f, 0.95f), // White
            new Color(0.10f, 0.24f, 0.46f), // Blue
            new Color(0.30f, 0.14f, 0.44f), // Purple
            new Color(0.10f, 0.34f, 0.25f), // Green
            new Color(0.42f, 0.12f, 0.14f), // Red
            new Color(0.40f, 0.28f, 0.10f)  // Gold
        };

        private string BridgeCfgPath => Path.Combine(Path.Combine(Path.Combine(Paths.GameRootPath, "MLLoader"), "UserData"), "BridgeOverlay.cfg");

        private static Vector2 GetMouseWin32()
        {
            GetCursorPos(out POINT pt);
            return new Vector2(pt.X, pt.Y);
        }

        private void Awake()
        {
            LoadBridgeUiSettings();
            _solidBgTex = new Texture2D(1, 1);
            _solidBgTex.SetPixel(0, 0, Color.white);
            _solidBgTex.Apply();
            _clearTex = new Texture2D(1, 1); _clearTex.SetPixel(0, 0, Color.clear); _clearTex.Apply();
            _glassTex = new Texture2D(1, 32); for (int y = 0; y < 32; y++) { float t = y / 31f; float shine = Mathf.Pow(t, 2.5f) * 0.28f; _glassTex.SetPixel(0, y, new Color(1f, 1f, 1f, 0.72f + shine)); } _glassTex.Apply();
        }

        private void Update()
        {
            if (_resizing)
            {
                if ((GetAsyncKeyState(0x01) & 0x8000) == 0)
                {
                    _resizing = false;
                    SaveBridgeUiSettings();
                }
                else
                {
                    GetCursorPos(out POINT pt); Vector2 cur = new Vector2(pt.X, pt.Y);
                    _windowRect.width = Mathf.Max(470f, _resizeStartSize.x + (cur.x - _resizeStartMouse.x));
                    _windowRect.height = Mathf.Max(340f, _resizeStartSize.y + (cur.y - _resizeStartMouse.y));
                }
            }

            if (_waitingForKey)
            {
                for (int vk = 0x70; vk <= 0x7B; vk++)
                {
                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                    {
                        _hotkeyVk = vk; _hotkeyName = "F" + (vk - 0x6F); _waitingForKey = false; SaveBridgeUiSettings(); break;
                    }
                }
                if ((GetAsyncKeyState(0x2D) & 0x8000) != 0) { _hotkeyVk = 0x2D; _hotkeyName = "Insert"; _waitingForKey = false; SaveBridgeUiSettings(); }
                if ((GetAsyncKeyState(0x24) & 0x8000) != 0) { _hotkeyVk = 0x24; _hotkeyName = "Home"; _waitingForKey = false; SaveBridgeUiSettings(); }
                return;
            }

            bool down = (GetAsyncKeyState(_hotkeyVk) & 0x8000) != 0;
            if (down && !_keyWasDown) { _visible = !_visible; if (_visible) { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; } }
            _keyWasDown = down;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            Color c = Palette[_colorIdx % Palette.Length];
            c.a = _alpha;

            Color prevCol = GUI.color;
            int st = _styleIdx % 3;
            if (st == 0) // Solid
            {
                GUI.color = new Color(c.r, c.g, c.b, _alpha);
                GUI.DrawTexture(_windowRect, _solidBgTex);
            }
            else if (st == 1) // Glass (стекло с верхним бликом и тонкой рамкой)
            {
                float gAlpha = Mathf.Clamp(_alpha, 0.18f, 0.88f);
                GUI.color = new Color(c.r * 0.85f + 0.15f, c.g * 0.85f + 0.15f, c.b * 0.85f + 0.15f, gAlpha);
                GUI.DrawTexture(_windowRect, _glassTex);
                GUI.color = new Color(1f, 1f, 1f, 0.35f);
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.y, _windowRect.width, 2), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.yMax - 1, _windowRect.width, 1), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.y, 1, _windowRect.height), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.xMax - 1, _windowRect.y, 1, _windowRect.height), _solidBgTex);
            }
            else // Neon (тёмный фон + яркая неоновая обводка по краям)
            {
                GUI.color = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, Mathf.Max(0.75f, _alpha));
                GUI.DrawTexture(_windowRect, _solidBgTex);
                Color neon = (_colorIdx % Palette.Length == 0 || _colorIdx % Palette.Length == 1) ? new Color(0.1f, 0.9f, 1f, 0.95f) : new Color(Mathf.Min(1f, c.r * 2.4f + 0.2f), Mathf.Min(1f, c.g * 2.4f + 0.2f), Mathf.Min(1f, c.b * 2.4f + 0.2f), 0.95f);
                GUI.color = neon;
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.y, _windowRect.width, 2), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.yMax - 2, _windowRect.width, 2), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.x, _windowRect.y, 2, _windowRect.height), _solidBgTex);
                GUI.DrawTexture(new Rect(_windowRect.xMax - 2, _windowRect.y, 2, _windowRect.height), _solidBgTex);
            }
            GUI.color = prevCol;

            GUIStyle winStyle = new GUIStyle(GUI.skin.window);
            winStyle.normal.background = _clearTex;
            winStyle.onNormal.background = _clearTex;
            winStyle.normal.textColor = (_colorIdx % Palette.Length == 1) ? Color.black : Color.white;

            Color prevBg = GUI.backgroundColor;
            Color prevContent = GUI.contentColor;
            GUI.backgroundColor = new Color(c.r, c.g, c.b, Mathf.Max(0.85f, _alpha));
            GUI.contentColor = (_colorIdx % Palette.Length == 1) ? Color.black : Color.white;

            _windowRect = GUI.Window(847291, _windowRect, DrawWindow, $"BepInEx <-> MelonLoader 0.7.5 Bridge v3.0.1 [{_hotkeyName}]", winStyle);

            GUI.backgroundColor = prevBg;
            GUI.contentColor = prevContent;
        }
        private void DrawWindow(int id)
        {
            string cfgPath = Path.Combine(Path.Combine(Path.Combine(Paths.GameRootPath, "MLLoader"), "UserData"), "MelonPreferences.cfg");
            SyncFromDisk(cfgPath);

            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Backend: Unity Mono (x64) | By GEclipseKnight");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_showThemePanel ? "Hide Theme/Key" : "Theme / Key", GUILayout.Width(115))) _showThemePanel = !_showThemePanel;
            GUILayout.EndHorizontal();

            if (_showThemePanel)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Color:", GUILayout.Width(50));
                string[] names = { "Dark", "White", "Blue", "Purple", "Green", "Red", "Gold" };
                for (int i = 0; i < names.Length; i++)
                {
                    if (GUILayout.Button(i == _colorIdx ? $"[{names[i]}]" : names[i])) { _colorIdx = i; SaveBridgeUiSettings(); }
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label($"Opacity: {Mathf.RoundToInt(_alpha * 100)}%", GUILayout.Width(100));
                float newAlpha = GUILayout.HorizontalSlider(_alpha, 0.0f, 1.0f, GUILayout.Width(180));
                if (Mathf.Abs(newAlpha - _alpha) > 0.005f) { _alpha = newAlpha; SaveBridgeUiSettings(); }
                GUILayout.Space(15);
                string[] styleNames = { "Solid", "Glass", "Neon" };
                if (GUILayout.Button($"Style: {styleNames[_styleIdx % 3]}", GUILayout.Width(105))) { _styleIdx = (_styleIdx + 1) % 3; SaveBridgeUiSettings(); }
                if (GUILayout.Button(_waitingForKey ? "Press F1-F12 / Ins..." : $"Key: {_hotkeyName}")) _waitingForKey = !_waitingForKey;
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open MLLoader\\Mods")) OpenFolder(Path.Combine(Path.Combine(Paths.GameRootPath, "MLLoader"), "Mods"));
            if (GUILayout.Button("Open BepInEx\\plugins")) OpenFolder(Path.Combine(Path.Combine(Paths.GameRootPath, "BepInEx"), "plugins"));
            if (GUILayout.Button("Melon Config")) OpenNotepad(cfgPath); if (GUILayout.Button("BepInEx Configs")) { string bc = Path.Combine(Path.Combine(Paths.GameRootPath, "BepInEx"), "config"); Directory.CreateDirectory(bc); OpenFolder(bc); }
            if (GUILayout.Button("Open Log")) OpenFolder(Path.Combine(Path.Combine(Paths.GameRootPath, "BepInEx"), "LogOutput.log"));
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            var mods = ML.MelonMod.RegisteredMelons;
            var plugins = ML.MelonPlugin.RegisteredMelons;
            var categories = ML.MelonPreferences.Categories;

            float scrollHeight = Mathf.Max(140f, _windowRect.height - (_showThemePanel ? 235f : 165f));
            _scroll = GUILayout.BeginScrollView(_scroll, GUI.skin.box, GUILayout.Height(scrollHeight));
                        var bepPlugins = BepInEx.Bootstrap.Chainloader.PluginInfos;
            int userBepCount = 0;
            foreach (var kv in bepPlugins) if (!kv.Key.Contains("MelonLoader.Loader")) userBepCount++;
            int totalMods = mods.Count + plugins.Count + userBepCount;

            if (GUILayout.Button($"{(_modsCollapsed ? "[+]" : "[-]")} Loaded Mods & Plugins ({totalMods})  [Melon: {mods.Count + plugins.Count} | BepInEx: {userBepCount}]", GUI.skin.box, GUILayout.ExpandWidth(true)))
                _modsCollapsed = !_modsCollapsed;

            if (!_modsCollapsed)
            {
                if (totalMods == 0)
                    GUILayout.Label("  No user mods loaded yet. Drop .dll mods into MLLoader\\Mods or BepInEx\\plugins.");
                else
                {
                    foreach (var p in plugins) GUILayout.Label($"  • [MelonPlugin] {p.Info.Name} v{p.Info.Version}");
                    foreach (var m in mods) GUILayout.Label($"  • [MelonMod] {m.Info.Name} v{m.Info.Version}");
                    foreach (var kv in bepPlugins)
                    {
                        if (kv.Key.Contains("MelonLoader.Loader")) continue;
                        var meta = kv.Value.Metadata;
                        GUILayout.Label($"  • [BepInEx] {meta.Name} v{meta.Version}");
                    }
                }
            }

            GUILayout.Space(8);
            int bepCfgCats = 0; foreach (var kv in bepPlugins) if (!kv.Key.Contains("MelonLoader.Loader") && kv.Value.Instance != null && kv.Value.Instance.Config.Count > 0) bepCfgCats++;
            if (!_autoCollapsedApplied && (categories.Count + bepCfgCats) > 5)
            {
                foreach (var c in categories) _collapsedCats.Add(c.Identifier); foreach (var kv in bepPlugins) _collapsedCats.Add("bep_" + kv.Key);
                _autoCollapsedApplied = true;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Mod Settings ({categories.Count + bepCfgCats})", GUILayout.Width(135));
            GUILayout.Label("Search:", GUILayout.Width(50));
            _searchQuery = GUILayout.TextField(_searchQuery, GUILayout.ExpandWidth(true));
            if (!string.IsNullOrEmpty(_searchQuery) && GUILayout.Button("X", GUILayout.Width(24))) _searchQuery = "";
            GUILayout.EndHorizontal();
            if (categories.Count == 0 && bepCfgCats == 0)
                GUILayout.Label("Loaded mods have not registered any configurable settings.");
            else
            {
                foreach (var cat in categories)
                {
                    if (cat.Entries == null || cat.Entries.Count == 0) continue; string cTitle = cat.DisplayName ?? cat.Identifier; if (!string.IsNullOrEmpty(_searchQuery) && cTitle.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    GUILayout.Space(4);
                    bool isCollapsed = _collapsedCats.Contains(cat.Identifier);
                    if (GUILayout.Button($"{(isCollapsed ? "[+]" : "[-]")} {cat.DisplayName ?? cat.Identifier} ({cat.Entries.Count})", GUI.skin.box, GUILayout.ExpandWidth(true)))
                    {
                        if (isCollapsed) _collapsedCats.Remove(cat.Identifier); else _collapsedCats.Add(cat.Identifier);
                    }
                    if (isCollapsed) continue;

                    foreach (var entry in cat.Entries)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Space(12);
                        GUILayout.Label(entry.DisplayName ?? entry.Identifier, GUILayout.Width(210));
                        object val = entry.BoxedValue;
                        string key = cat.Identifier + "." + entry.Identifier;

                        if (val is bool bVal)
                        {
                            if (!_boolBuffers.ContainsKey(key)) _boolBuffers[key] = bVal;
                            bool curB = _boolBuffers[key];
                            bool newVal = GUILayout.Toggle(curB, curB ? "Enabled" : "Disabled");
                            if (newVal != curB) { _boolBuffers[key] = newVal; entry.BoxedValue = newVal; }
                        }
                        else if (val != null)
                        {
                            if (!_textBuffers.ContainsKey(key)) _textBuffers[key] = Convert.ToString(val, CultureInfo.InvariantCulture);
                            string newStr = GUILayout.TextField(_textBuffers[key], GUILayout.ExpandWidth(true));
                            if (newStr != _textBuffers[key])
                            {
                                Type vt = val.GetType();
                                if (vt == typeof(int) || vt == typeof(long) || vt == typeof(short) || vt == typeof(byte)) newStr = Regex.Replace(newStr, "[^0-9-]", "");
                                else if (vt == typeof(float) || vt == typeof(double) || vt == typeof(decimal)) newStr = Regex.Replace(newStr, "[^0-9.,-]", "");
                                _textBuffers[key] = newStr;
                                ApplyStringValue(entry, vt, newStr);
                            }
                        }
                        GUILayout.EndHorizontal();
                    }
                }
            }
                        // Настройки плагинов BepInEx (BepInEx\config\*.cfg)
            foreach (var kv in bepPlugins)
            {
                if (kv.Key.Contains("MelonLoader.Loader") || kv.Value.Instance == null) continue;
                var cfgFile = kv.Value.Instance.Config;
                if (cfgFile == null || cfgFile.Count == 0) continue;

                string modName = kv.Value.Metadata.Name;
                string catKey = "bep_" + kv.Key;
                string cTitle = $"[BepInEx] {modName}";
                if (!string.IsNullOrEmpty(_searchQuery) && cTitle.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) < 0) continue;

                GUILayout.Space(4);
                bool isCollapsed = _collapsedCats.Contains(catKey);
                if (GUILayout.Button($"{(isCollapsed ? "[+]" : "[-]")} {cTitle} ({cfgFile.Count})", GUI.skin.box, GUILayout.ExpandWidth(true)))
                {
                    if (isCollapsed) _collapsedCats.Remove(catKey); else _collapsedCats.Add(catKey);
                }
                if (isCollapsed) continue;

                foreach (var pair in cfgFile)
                {
                    var entry = pair.Value;
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(12);
                    GUILayout.Label(pair.Key.Key, GUILayout.Width(210));
                    object val = entry.BoxedValue;
                    string key = catKey + "." + pair.Key.Section + "." + pair.Key.Key;

                    if (val is bool bVal)
                    {
                        if (!_boolBuffers.ContainsKey(key)) _boolBuffers[key] = bVal;
                        bool curB = _boolBuffers[key];
                        bool newVal = GUILayout.Toggle(curB, curB ? "Enabled" : "Disabled");
                        if (newVal != curB) { _boolBuffers[key] = newVal; entry.BoxedValue = newVal; }
                    }
                    else if (val != null)
                    {
                        if (!_textBuffers.ContainsKey(key)) _textBuffers[key] = Convert.ToString(val, CultureInfo.InvariantCulture);
                        string newStr = GUILayout.TextField(_textBuffers[key], GUILayout.ExpandWidth(true));
                        if (newStr != _textBuffers[key])
                        {
                            Type vt = entry.SettingType;
                            if (vt == typeof(int) || vt == typeof(long) || vt == typeof(short) || vt == typeof(byte)) newStr = Regex.Replace(newStr, "[^0-9-]", "");
                            else if (vt == typeof(float) || vt == typeof(double) || vt == typeof(decimal)) newStr = Regex.Replace(newStr, "[^0-9.,-]", "");
                            _textBuffers[key] = newStr;
                            try
                            {
                                if (vt.IsEnum) entry.BoxedValue = Enum.Parse(vt, newStr, true);
                                else if (vt == typeof(float) || vt == typeof(double) || vt == typeof(decimal)) entry.BoxedValue = Convert.ChangeType(newStr.Replace(',', '.'), vt, CultureInfo.InvariantCulture);
                                else entry.BoxedValue = Convert.ChangeType(newStr, vt, CultureInfo.InvariantCulture);
                            }
                            catch { }
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Settings"))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                    var lines = new List<string>();
                    foreach (var cat in categories)
                    {
                        if (cat.Entries == null || cat.Entries.Count == 0) continue; string cTitle = cat.DisplayName ?? cat.Identifier; if (!string.IsNullOrEmpty(_searchQuery) && cTitle.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        lines.Add("[" + cat.Identifier + "]");
                        foreach (var entry in cat.Entries)
                        {
                            string key = cat.Identifier + "." + entry.Identifier;
                            if (_textBuffers.TryGetValue(key, out string buf) && entry.BoxedValue != null) ApplyStringValue(entry, entry.BoxedValue.GetType(), buf);
                            object v = entry.BoxedValue;
                            if (v is bool b) { bool finalB = _boolBuffers.TryGetValue(key, out bool sb) ? sb : b; entry.BoxedValue = finalB; lines.Add(entry.Identifier + " = " + (finalB ? "true" : "false")); }
                            else if (v is string s) lines.Add(entry.Identifier + " = \"" + s.Replace("\"", "\\\"") + "\"");
                            else if (v != null) lines.Add(entry.Identifier + " = " + Convert.ToString(v, CultureInfo.InvariantCulture));
                        }
                        lines.Add("");
                    }
                    File.WriteAllLines(cfgPath, lines.ToArray()); foreach (var kv in bepPlugins) { try { if (!kv.Key.Contains("MelonLoader.Loader") && kv.Value.Instance != null) kv.Value.Instance.Config.Save(); } catch { } }
                    _statusMsg = "Saved MelonLoader & BepInEx settings!";
                }
                catch (Exception ex) { _statusMsg = "Save error: " + ex.Message; }
            }
            if (GUILayout.Button("Report Bug (GitHub)")) OpenFolder(string.Join("/", new[] { "https:/", "github.com", "GEclipseKnight", "BepInEx-MelonLoader-Bridge", "issues" }));
            if (GUILayout.Button($"Close [{_hotkeyName}]")) _visible = false;
            GUILayout.Space(22);
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_statusMsg)) GUILayout.Label(_statusMsg);
            GUILayout.EndVertical();

            // Увеличенная удобная зона захвата 28x28 в правом нижнем углу (◢) — тянется плавно без рывков!
            Rect gripRect = new Rect(_windowRect.width - 28, _windowRect.height - 28, 28, 28);
            GUI.Label(new Rect(_windowRect.width - 20, _windowRect.height - 20, 18, 18), "◢");
            if (Event.current.type == EventType.MouseDown && gripRect.Contains(Event.current.mousePosition))
            {
                _resizing = true;
                GetCursorPos(out POINT pt); _resizeStartMouse = new Vector2(pt.X, pt.Y);
                _resizeStartSize = new Vector2(_windowRect.width, _windowRect.height);
                Event.current.Use();
            }

            if (!_resizing) GUI.DragWindow();
        }
        private void SyncFromDisk(string cfgPath)
        {
            if (_loadedFromDisk || !File.Exists(cfgPath)) return;
            _loadedFromDisk = true;
            try
            {
                string curCat = null;
                foreach (string rawLine in File.ReadAllLines(cfgPath))
                {
                    string line = rawLine.Trim();
                    if (line.StartsWith("[") && line.EndsWith("]")) { curCat = line.Substring(1, line.Length - 2); continue; }
                    int eq = line.IndexOf('=');
                    if (curCat != null && eq > 0)
                    {
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim().Trim('"');
                        var entry = ML.MelonPreferences.GetCategory(curCat)?.GetEntry(k);
                        if (entry != null && entry.BoxedValue != null)
                        {
                            ApplyStringValue(entry, entry.BoxedValue.GetType(), v);
                            if (entry.BoxedValue is bool bb) _boolBuffers[curCat + "." + k] = bb;
                            else _textBuffers[curCat + "." + k] = Convert.ToString(entry.BoxedValue, CultureInfo.InvariantCulture);
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveBridgeUiSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BridgeCfgPath));
                File.WriteAllLines(BridgeCfgPath, new[]
                {
                    $"Vk={_hotkeyVk}",
                    $"KeyName={_hotkeyName}",
                    $"Color={_colorIdx}", $"Style={_styleIdx}",
                    $"Alpha={_alpha.ToString(CultureInfo.InvariantCulture)}",
                    $"Width={Mathf.RoundToInt(_windowRect.width)}",
                    $"Height={Mathf.RoundToInt(_windowRect.height)}"
                });
            }
            catch { }
        }

        private void LoadBridgeUiSettings()
        {
            try
            {
                if (!File.Exists(BridgeCfgPath)) return;
                foreach (string l in File.ReadAllLines(BridgeCfgPath))
                {
                    var p = l.Split('='); if (p.Length != 2) continue;
                    if (p[0] == "Vk") int.TryParse(p[1], out _hotkeyVk);
                    else if (p[0] == "KeyName") _hotkeyName = p[1];
                    else if (p[0] == "Color") int.TryParse(p[1], out _colorIdx); else if (p[0] == "Style") int.TryParse(p[1], out _styleIdx);
                    else if (p[0] == "Alpha") float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _alpha);
                    else if (p[0] == "Width" && float.TryParse(p[1], out float w)) _windowRect.width = Mathf.Max(470f, w);
                    else if (p[0] == "Height" && float.TryParse(p[1], out float h)) _windowRect.height = Mathf.Max(340f, h);
                }
            }
            catch { }
        }

        private static void ApplyStringValue(ML.MelonPreferences_Entry entry, Type t, string raw)
        {
            try
            {
                if (t.IsEnum) entry.BoxedValue = Enum.Parse(t, raw, true);
                else if (t == typeof(float) || t == typeof(double) || t == typeof(decimal)) entry.BoxedValue = Convert.ChangeType(raw.Replace(',', '.'), t, CultureInfo.InvariantCulture);
                else entry.BoxedValue = Convert.ChangeType(raw, t, CultureInfo.InvariantCulture);
            }
            catch { }
        }

        private static void OpenNotepad(string filePath)
        {
            try { if (!File.Exists(filePath)) { Directory.CreateDirectory(Path.GetDirectoryName(filePath)); File.WriteAllText(filePath, ""); } Process.Start(new ProcessStartInfo { FileName = "notepad.exe", Arguments = "\"" + filePath + "\"", UseShellExecute = true }); }
            catch { }
        }

        private static void OpenFolder(string path)
        {
            try { if (path.StartsWith("http") || Directory.Exists(path) || File.Exists(path)) Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); }
            catch { }
        }
    }
}
