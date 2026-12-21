FASTSTRAP: HOW TO USE
=====================

FastStrap is a lightweight launcher for Roblox on Windows. It keeps Roblox
updated and lets you change a few graphics and performance options.
It does not modify the game or inject anything.

SETUP (first time only)
1. Put FastStrap.exe anywhere you like (for example, your Documents folder).
2. Double-click FastStrap.exe.
3. Click "Configure settings", open the "Deployment" tab and press
   "Register". This makes the Play button on roblox.com open the game
   through FastStrap.

SETTINGS (Configure settings)
Roblox only accepts a short list of settings (since September 2025) and
ignores everything else, so FastStrap only offers settings that Roblox accepts.
Graphics: best visuals preset, renderer, anti-aliasing (MSAA), texture
  quality, model detail distance, graphics quality level, remove grass,
  disable grass animation, plain gray sky. If the game crashes or looks
  wrong, set Renderer to Default.
Performance: FPS cap (with 60 / 144 / 240 / 360 presets), disable DPI scaling,
  Alt+Enter fullscreen fix. The FPS cap is set in Roblox's own settings file.
Optimization (beta, use at own risk): Roblox CPU priority, stop Windows
  throttling Roblox, use the high-performance graphics card, High
  performance power plan while playing, lower background apps while playing,
  Windows Game Mode, turn off Game Bar recording. These only change Windows
  settings; they don't modify Roblox. With the two "while playing" options
  on, FastStrap stays in the background until Roblox closes, then puts
  everything back.
Filters (beta, use at own risk): Off, Realistic, Cinematic, Vivid, Warm,
  Cold or Custom (contrast, warmth, brightness, vignette), with a before and
  after preview. Applied from outside the game: while Roblox is the window in
  front, FastStrap changes that screen's colours and can lay a see-through
  dark edge over the Roblox window. Switch away and the screen is normal
  again. Colours don't change while Windows HDR is on. This is colour
  grading, not DLSS: Roblox doesn't support DLSS, and forcing it would mean
  modifying the game.
Profiles: save the settings on the Graphics, Performance, Optimization,
  Filters and FastFlags pages under a name (for example "Competitive" and
  "Pretty"). Switch profiles with one click on the home screen.
Integrations: show the game you're playing on Discord, and a small popup
  with the server's location after you join. Both read Roblox's own log
  file; nothing is added to Roblox. Server location is looked up with
  ipinfo.io.
Behavior: close FastStrap after launch, launch the installed version if you
  are offline.
Deployment: force Roblox reinstall, keep old Roblox versions, register
  Roblox links.
Appearance: theme (Dark, Light or AMOLED), accent color, and a custom
  background picture (PNG, JPG, BMP or GIF) with a fade slider so text
  stays readable.
  FastStrap keeps its own copy of the picture, so you can move or delete
  the original.
FastFlags: advanced. Type your own flags, one per line (Name=Value). Only
  flags on Roblox's allowed list are used.
Tools: show the exact flags file given to Roblox, check Roblox's log for
  settings it refused, open folders, clear Roblox logs, delete downloaded
  Roblox files, reset all settings.

Click "Save" to keep and apply your choices, or "Save and Launch" to save and start.
If you press "Close" with unsaved changes, FastStrap asks whether to save them.

TRAY ICON
While Optimization "while playing" options, a filter, Discord status or
server location are on, FastStrap stays in the system tray until Roblox
closes, then puts everything back and exits. Right-click the icon to stop
the filter or restore your power plan early.
Settings only take effect when Roblox starts, so close Roblox and launch it
again after changing them. If Roblox is already open when you press Launch,
FastStrap offers to close it for you.

PLAYING
Click "Launch Roblox" in FastStrap, or press Play on roblox.com.
FastStrap checks for updates, downloads them if needed, applies your
settings and starts Roblox. The first launch downloads all of Roblox, so it
takes a bit longer: FastStrap shows an install screen with the progress,
download speed and time left.

TROUBLESHOOTING
- Roblox won't start: set Renderer to Default, remove any custom FastFlags,
  and try again, or turn on "Force Roblox reinstallation".
- Play button doesn't use FastStrap: press "Register" again.
- Update failed: check your internet connection and try again.
- FastStrap crashed: a file named crash.log is saved in %LocalAppData%\FastStrap

UPDATES
When you launch Roblox, FastStrap checks for a new version of itself and
installs it first, then carries on starting the game. It only takes updates
from https://github.com/faststrapped/FastStrap. You can turn this off under
Behavior, and check by hand under About.

UNINSTALLING
Delete FastStrap.exe and the folder %LocalAppData%\FastStrap.
To get the normal Roblox launcher back, reinstall Roblox from roblox.com.

IMPORTANT
FastStrap is not made by or affiliated with Roblox. Using any third-party
launcher is at your own risk, and no one can guarantee your account's safety.

FOR DEVELOPERS: DISCORD STATUS
Discord status needs a Discord application ID:
1. Go to https://discord.com/developers/applications and create an app.
   Its name is what Discord shows after "Playing", e.g. "Roblox".
2. Copy its Application ID into AppId at the top of DiscordRpc.cs.
3. Rebuild. Until then the Discord option is greyed out.

FOR DEVELOPERS: RELEASING AN UPDATE
1. Raise <Version> in FastStrap.csproj (e.g. 1.3.0 -> 1.3.1).
2. Publish: dotnet publish -c Release (or Publish in Visual Studio).
3. On GitHub: Releases > Draft a new release. Tag: v1.3.1 (v + the same
   number). Attach the published FastStrap.exe (exactly that name).
   Publish the release (not as a pre-release or draft).
Everyone on an older version gets it on their next Roblox launch.
FastStrap checks the download against the SHA-256 checksum GitHub shows for
the file. If you code-sign FastStrap.exe, later updates must be signed with
the same certificate or FastStrap refuses them.
