# WinControlCenter

English | [简体中文](README.zh-CN.md)

A macOS-style control center for Windows 11: a frosted-glass panel that pops up from the tray.
One small exe, no dependencies to install.

<img src="docs/panel-en.png" width="300" alt="Light mode"> <img src="docs/panel-dark.png" width="300" alt="Dark mode">

## Features

- Wi-Fi and Bluetooth switches, showing the connected network or devices
- Night light, dark mode, Do Not Disturb, location services
- Screen brightness, volume, mute, and choice of playback device
- Now playing: cover, title, pause and skip (hidden when nothing is playing)
- Keep awake: no sleep, screen stays on, until you turn it off or quit
- Snip, lock, turn the screen off
- Opens with `Ctrl+Alt+C` (you can change it) or a click on the tray icon; closes with Esc or a click elsewhere

The interface is Chinese on Chinese Windows and English everywhere else.

## Install

Needs Windows 11 (x64). .NET Framework 4.8 is already part of it.

- **Installer**, `WinControlCenter-Setup.exe`: installs for the current user without administrator rights. Adds a Start menu entry, optional start with Windows, and an uninstaller.
- **Portable**, `WinControlCenter-portable.zip`: unzip to a permanent folder and run. "Start with Windows" is behind the gear in the panel. If you move the folder, run the app once by hand to fix that entry. Before deleting it, turn the option off and quit.

**SmartScreen warning.** The app is not code-signed, so Windows may show "Windows protected your PC" on first run. To run it anyway, choose *More info* > *Run anyway*. If you would rather not trust the download, build it yourself as described below.

## Tested on

| | |
|---|---|
| Windows | 11, build 26300, x64, administrator account with UAC off |
| Monitor | DELL U2720Q (brightness over DDC/CI) |

That is one desktop PC. **Not tested yet:** laptops (built-in screen brightness is implemented but has never run on one), standard accounts with UAC on, several monitors, Windows on ARM. Reports are welcome; please include your Windows build and monitor or laptop model.

## Known limits

- External monitors must support DDC/CI, and some need it enabled in their own menu. Docks, KVMs, DisplayLink, TVs and HDR mode often block it. The slider is hidden if no screen answers.
- With several screens there is one slider, and moving it sets all of them.
- Switching location services shows a UAC prompt unless the app runs as administrator.
- The glass effect needs *Settings > Personalization > Colors > Transparency effects*.

## Undocumented Windows interfaces

Windows has no public API for some of these switches, so a Windows update may break them:

| Feature | How it works | Code |
|---|---|---|
| Night light | Edits the state data in the registry. If the format is not recognized, the switch is disabled and nothing is written. | `src/Display.cs` |
| Do Not Disturb | The shell's internal `IQuietHoursSettings`. The switch is disabled if it is missing. | `src/Shell.cs` |
| Playback device | `IPolicyConfig` | `src/Audio.cs` |
| Location services | The `SystemSettingsAdminFlows.exe` helper that comes with Windows | `src/PowerAndLocation.cs` |
| Glass effect | `SetWindowCompositionAttribute` | `src/Panel.cs` |

## Build

Needs a [.NET SDK](https://dotnet.microsoft.com/download), 8 or later.

- `build.cmd` creates `bin\WinControlCenter.exe`.
- `release.cmd` creates the installer and the portable zip in `dist`. It also needs Inno Setup 6: `winget install JRSoftware.InnoSetup`.

The version number is in `WinControlCenter.csproj`. `WinControlCenter.exe --lang en` or `--lang zh` forces a language.

## License

[MIT](LICENSE)
