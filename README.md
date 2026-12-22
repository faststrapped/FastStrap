<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="Images/FastStrap-Wordmark-Dark.png">
  <img src="Images/FastStrap-Wordmark-Light.png" alt="FastStrap" width="420">
</picture>

**A lightweight, feature-packed launcher for Roblox on Windows.**

[![Latest release](https://img.shields.io/github/v/release/faststrapped/FastStrap?style=flat-square&color=3AA0FF)](https://github.com/faststrapped/FastStrap/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/faststrapped/FastStrap/total?style=flat-square&color=3AA0FF)](https://github.com/faststrapped/FastStrap/releases)
[![License](https://img.shields.io/github/license/faststrapped/FastStrap?style=flat-square)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?style=flat-square)

[**⬇️ Download FastStrap.exe**](https://github.com/faststrapped/FastStrap/releases/latest/download/FastStrap.exe)

</div>

---

FastStrap keeps Roblox up to date and lets you tune how it looks and runs, using only the settings Roblox allows. It never modifies the game, reads its memory or injects anything.

## ✨ Features

- **Recent games:** your last games on the home screen, back in with one click
- **Server finder:** list a game's public servers by lowest ping or fewest players and join the one you want
- **Recommended settings:** on first start FastStrap checks your PC and suggests *Performance*, *Balanced* or *Best visuals*
- **Graphics & performance:** renderer, anti-aliasing, texture quality, FPS cap, and a one-click *Best visuals* preset
- **Optimization** *(beta)*: Roblox priority, no power throttling, high-performance GPU, power plan and background apps while you play
- **Filters** *(beta)*: Realistic, Cinematic, Vivid, Warm, Cold or your own look, applied from outside the game
- **Profiles:** save setups like *Competitive* and *Pretty* and switch in one click
- **Integrations:** Discord status and a server location popup when you join a game
- **Look:** Dark, Light and AMOLED themes, accent colours and your own background picture
- **Automatic updates:** FastStrap keeps itself up to date
- **Languages:** English, Deutsch, Español, Français and Português (Brasil), picked on first start

## 🚀 Getting started

1. [Download **FastStrap.exe**](https://github.com/faststrapped/FastStrap/releases/latest/download/FastStrap.exe) and put it somewhere you keep it, like your Documents folder.
2. Open it and click **Launch Roblox**. The first launch downloads Roblox, so it takes a little longer.
3. To use FastStrap when you press **Play** on roblox.com, open **Configure settings → Deployment** and press **Register**.

Settings only apply when Roblox starts, so close Roblox and launch it again after changing them.

<details>
<summary><b>📖 All settings explained</b></summary>

<br>

| Page | What's there |
|---|---|
| **Graphics** | Best visuals preset, renderer, anti-aliasing (MSAA), texture quality, model detail, graphics level, grass and sky options. If the game crashes or looks wrong, set Renderer to *Default*. |
| **Performance** | FPS cap (60 / 144 / 240 / 360 presets), disable DPI scaling, Alt+Enter fullscreen fix. |
| **Optimization** *(beta)* | Roblox CPU priority, stop Windows throttling Roblox, high-performance graphics card, High performance power plan and lower background apps while playing, Windows Game Mode, Game Bar recording. These only change Windows settings. |
| **Filters** *(beta)* | Presets or your own contrast, warmth, brightness and vignette, with a before/after preview. Colours change while Roblox is in front and go back to normal when you switch away. Doesn't work with Windows HDR on. |
| **Profiles** | Save the settings above under a name and switch from the home screen. |
| **Integrations** | Discord status and server location. Both read Roblox's own log file. Server location is looked up with ipinfo.io. |
| **Behavior** | Close after launch, offline fallback, automatic updates. |
| **Deployment** | Force Roblox reinstall, keep old versions, register Roblox links. |
| **Appearance** | Theme, accent colour, custom background with a fade slider. |
| **FastFlags** | Advanced: your own flags, one per line. Only flags on Roblox's allowed list are used. |
| **Tools** | Show applied flags, check Roblox's log for refused settings, open folders, clear logs, reset everything. |

While a filter, the "while playing" optimizations or an integration are on, FastStrap stays in the system tray until Roblox closes, then puts everything back.

</details>

<details>
<summary><b>🛠️ Troubleshooting</b></summary>

<br>

- **Roblox won't start:** set Renderer to *Default*, remove custom FastFlags, or turn on *Force Roblox reinstallation*.
- **Play on roblox.com doesn't use FastStrap:** press *Register* again under Deployment.
- **Update failed:** check your internet connection and try again.
- **FastStrap crashed:** a `crash.log` is saved in `%LocalAppData%\FastStrap`. Please attach it when you [report an issue](https://github.com/faststrapped/FastStrap/issues).

**Uninstalling:** delete FastStrap.exe and the folder `%LocalAppData%\FastStrap`. To get the normal Roblox launcher back, reinstall Roblox from roblox.com.

</details>

## ❓ FAQ

**Can I get banned for using FastStrap?**
FastStrap doesn't modify Roblox: it downloads the official client, writes only settings on Roblox's allowed list, and changes Windows settings. Still, no one can guarantee any third-party launcher is safe, so use it at your own risk.

**Does it work on Mac or Linux?**
No, Windows 10 and 11 only.

**Can it add DLSS or shaders?**
No. Those would need changes inside the game. Filters change your screen's colours from outside Roblox instead.

## 🧑‍💻 Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows.

```
dotnet publish FastStrap -c Release
```

The exe ends up in `FastStrap/bin/Release/net10.0-windows/win-x64/publish/`.

<details>
<summary><b>Releasing an update</b></summary>

<br>

1. Raise `<Version>` in `FastStrap/FastStrap.csproj` (e.g. `1.3.0` → `1.3.1`).
2. Build with the command above.
3. Create a GitHub release tagged `v` + that version (e.g. `v1.3.1`) and attach `FastStrap.exe` with exactly that name. Don't mark it as a pre-release.

Everyone gets it on their next Roblox launch, and it's announced on Discord automatically. FastStrap checks each download against GitHub's SHA-256 checksum, and if you code-sign the exe, later updates must be signed with the same certificate.

**Adding a language:** copy `FastStrap/Languages/de.json`, rename it to the language's code (e.g. `it.json`), translate the right-hand side of every line, and add the language to `Languages` in `FastStrap/Loc.cs`. Anything left untranslated shows in English. Keep `{0}`, `{1}` and quotes as they are.

**Discord status** needs a Discord application ID: create an app at [discord.com/developers](https://discord.com/developers/applications) and paste its Application ID into `AppId` in `FastStrap/DiscordRpc.cs`.

</details>

---

<div align="center">
<sub>FastStrap is not made by, affiliated with or endorsed by Roblox Corporation.</sub>
</div>
