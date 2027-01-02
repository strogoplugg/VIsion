<p align="center">
  <strong>English</strong> · <a href="README.ru.md">Русский</a> · <a href="README.uk.md">Українська</a>
</p>

<p align="center">
  <a href="https://github.com/strogoplugg/VIsion/releases/latest"><img src="docs/screenshots/winter-en.png" width="100%" alt="VIsion Launcher · GTA VI" /></a>
</p>

<p align="center">
  <a href="https://github.com/strogoplugg/VIsion/releases/latest/download/VIsion-Setup.exe"><img src="assets/readme-badges/setup-en.svg" height="32" alt="Download setup" /></a>
  <a href="https://github.com/strogoplugg/VIsion/releases" title="All downloads"><img src="assets/readme-badges/total-en.svg" height="32" alt="All downloads" /><img src="assets/readme-badges/downloads.svg" height="32" alt="↓" /></a>
  <a href="https://github.com/strogoplugg/VIsion/releases/latest"><img src="assets/readme-badges/release.svg" height="32" alt="VIsion 5.8.1" /></a>
  <img src="assets/readme-badges/platform-en.svg" height="32" alt="Windows 10/11 x64" />
</p>

<p align="center"><sub>The counter includes all files downloaded from public releases. GitHub Actions checks it hourly.</sub></p>

<p align="center">
  <a href="#getting-started">Getting started</a> · <a href="#virage-benchmark">Benchmark</a> · <a href="#adaptive-triggers">Adaptive triggers</a> · <a href="#playing-with-friends">Playing with friends</a> · <a href="#help">Help</a> · <a href="https://github.com/strogoplugg/VIsion/releases/latest">Latest release</a>
</p>

**VIsion Launcher** runs your selected GTA VI runtime on Windows. Select **Play** for single-player or **Adjust graphics** to change its settings. On a supported VODKA Continued build, open **FasterMP** to play on a server.

> **Already installed?** Select **Check for updates** in VIsion. After updating, press **Ctrl+K** and search for **Version history** to see earlier release notes.

**New in 5.8.1:** FasterMP clean mode now recognizes the official Windows x64 build of VODKA Continued 1.1.6 Beta 2. New official stable and beta builds can also be verified automatically before starting FasterMP when their release layout and online code remain compatible.

**New in 5.8:** **Benchmark** now sits beside **Settings** in both navigation layouts. Run the same route before and after a graphics change, then compare the results. The benchmark is optional; ordinary play needs no extra download.

**From 5.7.9:** CNF uses FiveNine TrueKeys. VODKA uses the editable VIsion keyboard layout; it does not overwrite your external `bindings.ini`.

**New in 5.7.8:** Original CNF 2.0 replaces LARP More Better. Set its folder once, adjust graphics in VIsion and choose whether to share saves with VODKA Continued. The experimental HUD mod is not included; ReShade is not required.

**New in 5.6.1:** FasterMP downloads use the official signed file list; package downloads show real progress in the active theme. Supported graphics settings synchronize in both directions with the selected runtime.

**New in 5.6.2:** switching to FasterMP on supported clean Continued installations keeps shader-related launch settings unchanged. Long startup no longer expires the pending selected-server join request. Custom mods and genuine shader/driver changes may still require compilation.

**New in 5.6.3:** FasterMP always uses a clean session with only the verified client; existing third-party mods and their saved preferences remain intact for ordinary play. Confirm the warning before launching, or tick **Don't show again** to hide future warnings. Clean launch requires a verified stock Continued build and will refuse modified loaders.

**New in 5.6.4:** the exact verified original VISE 1.1.0 input shim is accepted with VISE initialization disabled during FasterMP; unknown or chained proxies remain blocked. The main Play banner fade follows the selected theme.

**New in 5.7:** graphics options are grouped and searchable, with explanations and an **Apply** button. Single-player readiness now checks the game files it actually needs. The starting screen stays open until the game window appears; press **Esc** on that screen to cancel the current launch.

**New in 5.7.1:** The **Play together** tab and the ViceTwice integration have been removed. VIsion ignores old ViceTwice invites and leaves existing `.asi` files alone. Use **FasterMP** to play on a server. The header now shows just the version, and FasterMP has a symmetrical globe icon.

## Getting started

You'll need Windows x64, your GTA VI files and a compatible runtime. The installer includes VIsion, its resources and launcher source code. The game, standalone server and third-party mods are separate.

Starting with VIsion 5.3.34, setup and the launcher follow your Windows display language. English, Russian and Ukrainian are supported. Other languages fall back to English. Select **EN**, **RU** or **UA** at the top of the launcher. VIsion remembers your choice when you reopen it.

1. Download and run **[VIsion-Setup.exe](https://github.com/strogoplugg/VIsion/releases/latest/download/VIsion-Setup.exe)**.
2. Open **Settings**. If VIsion didn't find the game, select the folder containing `game_scarlett_master.exe`.
3. Select **VODKA Continued** (`vodka-continued.exe`), **VODKA** (`vodka.exe`), or **CNF**. For CNF, select the extracted runtime folder and your game executable separately in **Settings**.
4. If you want [adaptive triggers](#adaptive-triggers), set them up before starting the game. Then select **Play**.

The **Play** button starts the selected runtime. You can still use **Quick launch** from other tabs when the window has room. If the game is already running, VIsion prevents a second launch.

## VIrage Benchmark

1. Select VODKA Continued, close the game and FasterMP, and open **Benchmark → Install**. VIsion downloads the verified [VIrage 1.1.2 Windows package](https://github.com/VIrage-bench/VIrage/releases/tag/v1.1.2). **Update** checks the compatible version; **Uninstall** removes the component, not your saved reports.

2. For a first run, leave **Quick** selected and press **Run benchmark**. There are ten routes, three presets, optional warm-up and 1, 3 or 5 measured repeats. Warm-up does not enter the results. **Esc** cancels the test.

3. Open **History and comparison**. Select up to four runs to compare average FPS, 1% and 0.1% lows, frame times and available hardware readings. A dash means no reading. Export a **PNG** to share a chart or **JSON** for the measurements. Keep the route the same and change one setting at a time: an interrupted or disturbed capture cannot establish a performance gain.

**Compatibility:** Legacy accepts verified Windows x64 VODKA Continued 1.1.5, 1.1.6 Beta 1 and Beta 2. Native requires the verified Beta 2 Native executable and a prepared cache. Frame generation is off for measurements. CNF benchmarking is not supported.

## CNF 2.0 and shared saves

**Set up CNF.** Use a separate folder for Original CNF 2.0, build `ee424ca0e9`. In **Settings → CNF runtime folder**, select the extracted folder containing `launch.cmd` and `bin/cnf.exe` (its enclosing folder is also accepted if unambiguous). Select your own game executable, then choose CNF on the Play screen. The game and CNF runtime are not bundled. VIsion no longer offers LARP More Better; it does not delete your old installation.

**Graphics and controls.** Change CNF's resolution, FOV and other native options from the launcher. Desktop, custom and 21:9/32:9 sizes keep the world wide; stock menus and HUD remain centered. For keyboard and mouse controls, install the matching [FiveNine TrueKeys game module](https://github.com/FiveNine/truekeys/releases/tag/v0.7.1) and CNF adapter separately. VIsion checks them before editing the active mapping. After calibration, drill/gym recognition in CNF identifies the on-screen prompt; it does not supply analog trigger pressure.

**Mods and multiplayer.** CNF has its own compatibility page. **Transfer mods from VODKA** checks the source first: only compatible TrueKeys mouse settings can be copied to a new target configuration with confirmation. It does not copy DLLs, ASIs or loaders. FasterMP is not available on CNF. Ultimate Edition and Vice City Pack controls are not available for CNF.

**Shared saves are optional.** Close the game and both runtimes. In **Settings → Shared saves**, choose **Use VODKA saves** or **Use CNF saves** and confirm the source. Use your own matching profile and supported game build. VIsion copies game progress in either direction, backs up slots before replacing them and asks which copy to keep if both have changed. Mod-specific records and graphics settings stay separate. After the first import, load the intended slot in-game before continuing.

**Previously installed the experimental add-on?** VIsion 5.8 does not include, require or automatically remove it. Close CNF and remove only the old `VI-CNF2-Ultrawide.addon64` from its add-on folder. If ReShade was installed solely for it, use ReShade Setup's **Uninstall** for the same `cnf.exe`. Leave other mods and loaders in place.

## Adaptive triggers

Use the mouse buttons to ease off each trigger at the gym or keep the drill in the pink zone. **VIsion 5.8 supports automatic detection on verified VODKA Continued 1.1.5, 1.1.6-beta.1 and 1.1.6-beta.2 for Windows x64.** Automatic detection is disabled for earlier builds. If you still use 1.1.2 or 1.1.2-beta.2, [VIsion 5.3.35](https://github.com/strogoplugg/VIsion/releases/tag/v5.3.35) is the last release with automatic detection for those builds.

**Before launching the game**, press <kbd>Ctrl</kbd> + <kbd>M</kbd> or select **Adaptive trigger settings (PC)**. Enable **Detect minigames automatically** and choose the modes you want.

| Mode | How to use it | Manual toggle |
| --- | --- | --- |
| **Gym** | Hold the left and right mouse buttons as prompted. Each hand releases independently. Start with **900 ms**. Choose 500 ms for a faster release or 1400 ms for a slower one. | <kbd>Ctrl</kbd> + <kbd>F9</kbd> |
| **Container drill** | Hold the left mouse button to build pressure. It reaches **30% in 0.6 seconds**. Release briefly to ease off, then press again to continue from the current level. | <kbd>F7</kbd> |

**If the drill isn't detected**, enable **Detect the drill by the mouse indicator**. This optional feature checks a small area in the centre of the active game window. It doesn't save or send screenshots.

If you enabled a mode manually, press the same shortcut again when you're done. Select **How it works** to reopen the guide.

## Playing with friends

The options below apply to supported VODKA Continued installations, not CNF.

- **FasterMP servers.** Open **FasterMP**, enter your player name and search the server list. Choose **Join** next to a server with a free slot.
- **VODKA Continued versions.** Select the original Windows x64 core from the [official releases](https://git.gtahub.st/ClemEsBot1/vodka-continued/releases). Known builds are checked against pinned hashes. For a new, unrecognized build, VIsion needs internet access to download the official archive for verification only, check its published SHA-256 checksum and compare the core, shaders and stock native helpers. This can take up to two minutes and may repeat after restarting VIsion or after a temporary verification expires. VIsion does not install or overwrite your core. If verification fails or the expected release layout or online code changes, launch remains blocked. The game may prepare shaders again on the first launch after a core or graphics driver update.
- **Direct LAN / IP.** In FasterMP, enter your name, the host address and UDP port for direct LAN connection. The main **Play** button starts single-player.
- **Hosting.** Only VIsion administrators can create a server from the launcher. Other players can still browse servers and join.

## Launcher features

| Section | What you can do |
| --- | --- |
| **Controls and graphics** | Edit your VIsion keyboard layout and supported graphics options for VODKA. For CNF keyboard and mouse controls, use its separate compatible TrueKeys installation. |
| **Mods** | VODKA uses its own catalogue. In CNF, inspect compatibility first; only verified TrueKeys mouse settings can be transferred. |
| **Add-ons** | Sync the Ultimate Edition and Vice City Pack toggles with VODKA Continued. |
| **Benchmark** | Measure frame pacing with VIrage, compare runs and export PNG/JSON. |
| **Appearance** | Choose from 10 themes, side or bottom navigation and three languages. Toggle snow, festive lights and hats separately. |

### Winter intro

Choose the New Year theme and select **Preview intro** in Settings. The logo rides in on a sleigh and a gift flies out of its star. Click or press <kbd>Esc</kbd> to skip it.

## Help

<details>
<summary><b>Automatic detection is unavailable</b></summary>

Check the VIsion and VODKA Continued versions and select the original `vodka-continued.exe`. The launcher verifies its checksum and places a compatible engine alongside it. VIsion needs write access to that folder. The original stays in place. Leave the `vodka-continued-vision-*.exe` files to VIsion.

</details>

<details>
<summary><b>A friend can't connect</b></summary>

Check that the server is running and that the host address and UDP port match.

</details>

<details>
<summary><b>Report a problem</b></summary>

[Open an issue](https://github.com/strogoplugg/VIsion/issues/new) with the launcher and runtime versions, steps to reproduce the problem and the expected result. Remove IP addresses, passwords, tokens and personal paths from screenshots and logs.

</details>

## Building from source

Use the `source-<version>` folder provided by the [installer for your release](https://github.com/strogoplugg/VIsion/releases). The default branch contains an older launcher in `src`.

Copy the entire versioned folder to a writable location on Windows with .NET Framework 4.8. Open PowerShell in the copy and run

```powershell
.\src\Build.cmd
```

You'll find `VIsion.exe` next to the `src` and `assets` folders. For the modified VODKA Continued engines and the GPLv3 licence, download the **source.zip** archive attached to the [matching release](https://github.com/strogoplugg/VIsion/releases).
