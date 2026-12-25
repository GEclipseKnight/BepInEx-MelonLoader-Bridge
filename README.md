<p align="center"><a href="https://github.com/GEclipseKnight/BepInEx-MelonLoader-Bridge/releases"><img src="https://github.com/GEclipseKnight/BepInEx-MelonLoader-Bridge/raw/main/banner.svg" alt="BepInEx + MelonLoader 0.7.5 Bridge" width="100%"/></a></p>

<p align="center">
  <img src="logo.jpg" width="340">
</p>

<p align="center">
  <b>Run BepInEx 5 / 6 plugins and modern MelonLoader 0.7.5+ mods simultaneously in any 64-bit Unity game!</b><br>
  <a href="../../releases/latest"><b>⬇️ Download Latest Release (v3.0.1)</b></a> &nbsp;•&nbsp;
  <a href="../../issues"><b>🐛 Report a Bug</b></a> &nbsp;•&nbsp;
  <a href="../../discussions/1"><b>🗳️ 32-bit Support Poll</b></a>
</p>

---

## ⭐ Support the Project / Поддержать проект

If this bridge helped you run your favorite mods easily, please **give this repository a Star (⭐)** at the top right! Your support motivates future updates, faster MelonLoader upgrades, and new tools for the Unity modding community.
*(Если этот мост помог вам легко запустить любимые моды — пожалуйста, поставьте **звёздочку (⭐)** репозиторию в правом верхнем углу! Это очень помогает развитию проекта и выходу новых обновлений).*

## 🔥 Key Features / Главные особенности
* **Modern MelonLoader 0.7.5 Core:** Rebuilt internal core and dependencies for full compatibility with modern `0.7.x` mods and the latest Unity 6 builds.
* **Full Unity Mono & IL2CPP Support:** Dedicated x64 packages for both **Unity Mono** (`BepInEx 5.4.23.6` + `Mono.dll`) and **Unity IL2CPP** (`BepInEx 6` + custom lightweight `Il2Cpp.dll` support module).
* **Universal In-Game Bridge Menu (`F1`):** Press **`F1`** in **any** Unity Mono or IL2CPP game (works even with the new Unity Input System or stripped IMGUI) to view loaded MelonLoader mods & plugins, edit `MelonPreferences` settings live, customize window colors & styles (**Solid**, **Glass**, **Neon**), open mod folders, or submit a bug report directly to GitHub.
* **Automatic Mod Sorter:** Drop `.dll` mods anywhere in the game root or legacy `Mods`/`Plugins`/`UserLibs` folders — the bridge automatically detects their metadata (`MelonInfo`, `MelonPluginInfo`, `BepInPlugin`) and moves them to `MLLoader\Mods`, `MLLoader\Plugins`, `MLLoader\UserLibs`, or `BepInEx\plugins`.
* **Smart Environment Diagnostics & GitHub Auto-Recovery:** Automatically warns you in the console if you downloaded the wrong backend (Mono vs IL2CPP), launched a 32-bit game, or left conflicting legacy proxy files (`version.dll`, `dobby.dll`, old `MelonLoader` folders). If core `MLLoader` files are missing or accidentally deleted, the bridge automatically downloads and restores them from GitHub Releases.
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

## 🛠️ Tested Games / Проверенные игры

### Unity Mono
* **Clone Drone in the Danger Zone** (Unity 6000.3.13f1 Mono)
* **Water TD** (Unity 6000.6.8f1 Mono)
* **R.E.P.O.** (Unity 6000.3.17f1 Mono)
* **Content Warning** (Unity 6000.0.67f1 Mono)
* **Subnautica** (Unity 2019.4.36f1 Mono)
* **Initial Drift Online** (Unity 2019.4.41f2 Mono)

### Unity IL2CPP
* **Gang Beasts** (Unity 2021.3.33f1 IL2CPP)
* **Vampire Survivors** (Unity 6000.0.62f1 IL2CPP)
* **Among Us** (Unity 2022.3.44f1 IL2CPP)
* **Papers, Please** (Unity 2020.3.34f1 IL2CPP)
* *And any other 64-bit Unity Mono or IL2CPP game!*

---

## 📜 Credits & License
* Rebuilt for **MelonLoader 0.7.5**, custom `Il2Cpp.dll` support module, in-game `F1` bridge overlay, auto-mod sorter & environment diagnostics developed and maintained by **GEclipseKnight**.
* Based on the open-source architecture of [BepInEx](https://github.com/bepinex/bepinex), [MelonLoader](https://github.com/lavagang/melonloader), [Tomlet](https://github.com/SamboyCoding/Tomlet) and [BepInEx.MelonLoader.Loader](https://github.com/BepInEx/BepInEx.MelonLoader.Loader).
* Licensed under **LGPL-2.1**.
