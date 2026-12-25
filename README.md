<h1 align="center">BepInEx + MelonLoader Bridge (Next-Gen)</h1>

<p align="center">
  <b>Universal All-in-One Modding Bridge for Unity Mono & IL2CPP by GEclipseKnight</b><br>
  Run <b>BepInEx 5 / 6</b> plugins and modern <b>MelonLoader 0.7.5+</b> mods simultaneously in any 64-bit Unity game (Unity 2018 – Unity 6+)!
</p>
<p align="center">
  <img src="logo.jpg" width="300">
</p>

## 🔥 Key Features / Главные особенности
* **Modern MelonLoader 0.7.5 Core:** Rebuilt internal core and dependencies for full compatibility with modern `0.7.x` mods and the latest Unity 6 builds.
* **Full Unity Mono & IL2CPP Support:** Dedicated x64 packages for both **Unity Mono** (`BepInEx 5.4.23.6` + `Mono.dll`) and **Unity IL2CPP** (`BepInEx 6` + custom lightweight `Il2Cpp.dll` support module).
* **Universal In-Game Bridge Menu (`F1`):** Press **`F1`** in **any** Unity Mono or IL2CPP game (works even with the new Unity Input System or stripped IMGUI) to view loaded MelonLoader mods & plugins, edit `MelonPreferences` settings live, open mod folders, or submit a pre-filled bug report directly to GitHub.
* **Automatic Mod Sorter:** Drop `.dll` mods anywhere in the game root or legacy `Mods`/`Plugins`/`UserLibs` folders — the bridge automatically detects their metadata (`MelonInfo`, `MelonPluginInfo`, `BepInPlugin`) and moves them to `MLLoader\Mods`, `MLLoader\Plugins`, `MLLoader\UserLibs`, or `BepInEx\plugins`.
* **Smart Environment Diagnostics:** Automatically warns you in the console if you downloaded the wrong backend (Mono vs IL2CPP), launched a 32-bit game, missed `SupportModules`, or left conflicting legacy proxy files (`version.dll`, `dobby.dll`, old `MelonLoader` folders).
* **Seamless Upgrade from v3.0.0:** Extract v3.0.1 over v3.0.0 with file replacement — legacy `UserData` configs are migrated into `MLLoader\UserData` and outdated v3.0.0 dependencies are cleaned up automatically.

---

## 📦 Installation & Updating / Установка и обновление

1. Download the archive matching your game's Unity backend from the **[Releases](../../releases)** page:
   * **Unity Mono (`MonoBleedingEdge` folder):** **`BepInEx-MelonLoader-Bridge-v3.0.1-UnityMono-x64.zip`**
   * **Unity IL2CPP (`GameAssembly.dll` file):** **`BepInEx-MelonLoader-Bridge-v3.0.1-UnityIL2CPP-x64.zip`**
2. Extract all files into your game's root folder (where the game's `.exe` is located). *(If updating from **v3.0.0**, simply confirm file replacement).*
3. Place your mods in the corresponding folders (or let the **Automatic Mod Sorter** organize them on launch):
   * **BepInEx 5 / 6 mods (`.dll`):** `GameFolder\BepInEx\plugins\`
   * **MelonLoader 0.7.x mods (`.dll`):** `GameFolder\MLLoader\Mods\`
   * **MelonLoader 0.7.x plugins (`.dll`):** `GameFolder\MLLoader\Plugins\`
   * **MelonLoader libraries (`.dll`):** `GameFolder\MLLoader\UserLibs\`
4. Launch the game and press **`F1`** anytime to open the **MelonLoader Bridge Menu**!

---
🗳️ **Community Poll:** [Do you need 32-bit (x86) support? Vote here!](https://github.com/GEclipseKnight/BepInEx-MelonLoader-Bridge/discussions/1)  
🐛 **Found a bug or game issue?** [Report it on GitHub Issues](https://github.com) (or press **`F1`** in-game and click **Report Bug**).
---

## 🛠️ Tested Games / Проверенные игры

### Unity Mono
* **Water TD** (Unity 6000.6.8f1 Mono)
* **R.E.P.O.** (Unity 6000.3.17f1 Mono)
* **Content Warning** (Unity 6000.0.67f1 Mono)
* **Subnautica** (Unity 2019.4.36f1 Mono)
* **Initial Drift Online** (Unity 2019.4.41f2 Mono)

### Unity IL2CPP
* **Vampire Survivors** (Unity 6000.0.62f1 IL2CPP)
* **Among Us** (Unity 2022.3.44f1 IL2CPP)
* **Papers, Please** (Unity 2020.3.34f1 IL2CPP)
* *And any other 64-bit Unity Mono or IL2CPP game!*

---

## 📜 Credits & License
* Rebuilt for **MelonLoader 0.7.5**, custom `Il2Cpp.dll` support module, in-game `F1` bridge overlay, auto-mod sorter & environment diagnostics developed and maintained by **GEclipseKnight**.
* Based on the open-source architecture of [BepInEx](https://github.com/BepInEx/BepInEx), [MelonLoader](https://github.com/LavaGang/MelonLoader), [Tomlet](https://github.com/SamboyCoding/Tomlet) and [BepInEx.MelonLoader.Loader](https://github.com/BepInEx/BepInEx.MelonLoader.Loader).
* Licensed under **LGPL-2.1**.
