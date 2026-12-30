# Third-party notices

Kaiju Thermals itself is MIT licensed (see `LICENSE`). The app also contains the components
below, unmodified, each under its own license. Full license texts are in the `licenses` folder.

| Component | Version | License | Source code |
|---|---|---|---|
| [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | 0.9.6 | MPL-2.0 | https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6 |
| [BlackSharp.Core](https://github.com/Blacktempel/BlackSharp) | 1.0.7 | MPL-2.0 | https://github.com/Blacktempel/BlackSharp |
| [DiskInfoToolkit](https://github.com/Blacktempel/DiskInfoToolkit) | 1.1.2 | MPL-2.0 | https://github.com/Blacktempel/DiskInfoToolkit/tree/1.1.2 |
| [RAMSPDToolkit-NDD](https://github.com/Blacktempel/RAMSPDToolkit) | 1.4.2 | MPL-2.0 | https://github.com/Blacktempel/RAMSPDToolkit/tree/1.4.2 |
| [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules), signed modules inside LibreHardwareMonitorLib | 0.1.6 | LGPL-2.1 | Attached to each release |
| [PawnIO](https://pawnio.eu) driver, as its official installer `PawnIO_setup.exe` | 2.2.0 | GPL-2.0-or-later with exception | Attached to each release |
| [HidSharp](https://software.seekye.com/hidsharp) | 2.6.4 | Apache-2.0 | https://software.seekye.com/hidsharp |
| [Mono.Posix.NETStandard](https://github.com/mono/mono.posix) | 1.0.0 | MIT | https://github.com/mono/mono.posix |
| [.NET runtime, WPF and Windows Forms](https://github.com/dotnet), System.IO.Ports, System.Management | 10.0 | MIT | https://github.com/dotnet |

## PawnIO

PawnIO - Input-output driver. Copyright (C) namazso <admin@namazso.eu>.

The installer is the unmodified official release from https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0
(SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`). It only runs if you choose
*Enable CPU temperature*, in the app or its setup, and PawnIO isn't installed yet. PawnIO is a separate program: Kaiju Thermals talks to
it, through LibreHardwareMonitorLib, only over the driver's device IO control interface. The author's full
license statement, including the exception that covers this, is in `licenses/PawnIO-README.md`.

The source code for PawnIO 2.2.0 and PawnIO.Modules 0.1.6 is in `KaijuThermals-<version>-third-party-sources.zip`,
next to the app's own download on the
[releases page](https://github.com/Juanpro621/kaiju-thermals/releases).

## HidSharp

Copyright 2010-2025 James F. Bellinger <http://software.seekye.com/hidsharp>

## .NET and Mono.Posix.NETStandard

Mono.Posix is Copyright (c) 2021 Mono Project (`licenses/Mono.Posix-MIT.txt`). .NET is Copyright (c) .NET
Foundation and Contributors. The .NET license and
its own third-party notices are in `licenses/dotnet` in the release zip and the installed folder.

## Inno Setup

The installer is made with [Inno Setup](https://jrsoftware.org/isinfo.php), Copyright (C) 1997-2026 Jordan Russell,
portions Copyright (C) 2000-2026 Martijn Laan.
