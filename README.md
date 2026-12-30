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

1. Download `KaijuThermals-<version>-win-x64.zip` from the
   [latest release](https://github.com/Juanpro621/kaiju-thermals/releases/latest).
2. Unzip it anywhere you like (e.g. `C:\Tools\KaijuThermals`) and run `KaijuThermals.exe`.
   It's a single self-contained exe for Windows 10/11 x64: no .NET or other install needed.
3. Windows may show *"Windows protected your PC"* because the exe isn't code-signed:
   click **More info → Run anyway**.
4. For CPU temperature, right-click the kaiju and pick **Enable CPU temperature** ([details](#cpu-temperature)).

To uninstall, turn off *Start with Windows* if you use it, choose *Exit* from the menu and delete the folder. If you enabled CPU temperature and no other
hardware monitor needs it, also remove *PawnIO* in Windows Settings → Apps.

## Build from source

Windows 10/11 (x64) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet run --project src/KaijuMonitor
```

Build the single self-contained exe (`publish/KaijuThermals.exe`):

```powershell
dotnet publish src/KaijuMonitor -p:PublishProfile=win-x64
```

Build the release zips, with license notices and third-party sources, using `pwsh tools/package.ps1`.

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
  Keep the exe somewhere other programs can't change it, such as a folder in `C:\Program Files`: whatever sits at
  that path is started with admin rights.

Without them the kaiju still works; it just judges heat from the GPU only.

## Using it

- **Drag** the kaiju to move it. The position is remembered.
- **Right-click** the kaiju, or use the tray icon, for the menu: show/hide numbers, click-through,
  size (2x–6x), reset position, enable CPU temperature, start with Windows, exit.
- **Left-click the tray icon** to hide or show the kaiju.
- **Click-through** lets the mouse pass straight through it; turn it off again from the tray icon.
- Hover the kaiju for full details (sensor names, GPU hot spot, RAM in GB).
- Tune thresholds in `settings.json` next to `KaijuThermals.exe` (`CpuWarm`, `CpuHot`, `GpuWarm`, `GpuHot`, `RamStuffed`, `PollMilliseconds`).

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
