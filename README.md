# Kaiju Thermals

A tiny pixel-art kaiju that lives on top of your Windows desktop and acts out how your PC is doing:
it naps when things are quiet, stomps when you're working it hard, sweats when it warms up and
breathes atomic fire when your CPU or GPU runs hot.

![The kaiju's moods: sleepy, chill, busy, warm, hot, stuffed cheeks](docs/kaiju-moods.png)

*Sleepy · chill · busy · warm · hot · cheeks full of RAM*

| Mood | When | What it does |
|---|---|---|
| Sleepy | Cool and idle for 20 s | Eyes shut, slow breathing, Zzz |
| Chill | Normal | Bobs and blinks |
| Busy | CPU or GPU load ≥ 45 % | Stomps in place, looking up |
| Warm | CPU ≥ 70 °C or GPU ≥ 75 °C | Sweats, spines glow orange |
| Hot | CPU ≥ 82 °C or GPU ≥ 88 °C | Spines glow blue, shakes, breathes atomic fire, smokes |
| + Stuffed | RAM ≥ 85 % | Hamster cheeks |

Temperatures come from [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor);
RAM from Win32. Thresholds have 3 °C of hysteresis so the kaiju doesn't flicker between moods.

## Install

For Windows 10/11 x64. Nothing else needs to be installed first.

1. Download `KaijuThermals-<version>-setup.exe` from the
   [latest release](https://github.com/Juanpro621/kaiju-thermals/releases/latest) and run it.
2. Windows may show *"Windows protected your PC"* because it isn't code-signed:
   click **More info → Run anyway**.
3. Choose whether the kaiju should start with Windows and show the [CPU temperature](#cpu-temperature).

To update, run the newer setup; your settings are kept. To uninstall, use Windows Settings → Apps. The PawnIO driver
has its own entry there, so you can keep it if another hardware monitor needs it.

### Portable version

`KaijuThermals-<version>-win-x64.zip` holds a single exe that runs from any folder. To remove it, turn off
*Start with Windows* if you use it, choose *Exit* from the menu, then delete the exe and `%LOCALAPPDATA%\KaijuThermals`.

## Build from source

Windows 10/11 (x64) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet run --project src/KaijuMonitor
```

Build the single self-contained exe (`publish/KaijuThermals.exe`):

```powershell
dotnet publish src/KaijuMonitor -p:PublishProfile=win-x64
```

Build everything for a release (installer, portable zip, third-party sources) with `pwsh tools/package.ps1`. It needs
[Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

The app icon is generated from the sprite sheet with `pwsh tools/make-icon.ps1`.

## CPU temperature

GPU temperature, loads and RAM work as a normal user. **CPU temperature needs two things:**

1. The **PawnIO** driver. Its official installer is built into the exe, so there is nothing else to download.
2. The app running **as administrator**.

Right-click the kaiju (or the tray icon) and pick **Enable CPU temperature**. After one Windows admin prompt,
PawnIO's own installer window opens if the driver is missing, and the kaiju comes back with CPU temperature on.
The driver stays installed; next time, the same menu item just restarts the kaiju as administrator.

## Start with Windows

Right-click the kaiju and tick **Start with Windows**. It starts the same way it is running when you tick it:

- **Without CPU temperature:** as a normal startup app.
- **With CPU temperature on:** as administrator through a Windows scheduled task, so there is no prompt at login.
  Use the installed version for this: all its files are in `C:\Program Files`, where other programs can't change them.
  The portable exe unpacks some of its files to your temp folder, so malware could use it to get admin rights.

Without them the kaiju still works; it just judges heat from the GPU only.

## Using it

- **Drag** the kaiju to move it. The position is remembered.
- **Right-click** the kaiju, or use the tray icon, for the menu: show/hide numbers, click-through,
  size (2x–6x), reset position, enable CPU temperature, start with Windows, exit.
- **Left-click the tray icon** to hide or show the kaiju.
- **Click-through** lets the mouse pass straight through it; turn it off again from the tray icon.
- Hover the kaiju for full details (sensor names, GPU hot spot, RAM in GB).
- Tune thresholds in `%LOCALAPPDATA%\KaijuThermals\settings.json` (`CpuWarm`, `CpuHot`, `GpuWarm`, `GpuHot`, `RamStuffed`, `PollMilliseconds`).

It won't show over games in *exclusive* fullscreen; borderless windowed is fine.

## Changing the art

All the pixel art is plain text in [`src/KaijuMonitor/Kaiju/kaiju.sprites`](src/KaijuMonitor/Kaiju/kaiju.sprites):
a palette, the 28×24 kaiju, overlays (blink, roar, cheeks, footsteps) and effects (sweat, Zzz, smoke, breath).
Edit the characters, preview every mood without building, then rebuild:

```powershell
pwsh tools/preview-sprites.ps1   # writes docs/kaiju-moods.png
```

## License

MIT, see [LICENSE](LICENSE). The exe also contains third-party components under their own licenses, including
[LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0) and the
[PawnIO](https://pawnio.eu) driver installer (GPL-2.0): see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
