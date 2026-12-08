# bHiVE PC Checker

A Windows command-line utility for quick PC hardware and system checks. It displays system information, runs automatic diagnostics, guides you through interactive display/keyboard/pointer checks, and calculates a weighted overall score.

## Download

[Download the latest release](https://github.com/saidulkarim/PcCheck/releases) (currently **v1.0.1 pre-release**). Choose the executable that matches the target PC's architecture.

## Features

- **System information:** computer model, motherboard, BIOS version and serial number, graphics adapters and display resolution, and Windows version.
- **Storage:** checks reported health and available reliability data for internal disks. USB disks are excluded.
- **RAM:** reports installed memory and runs a small managed-memory pattern check. This is not a replacement for a bootable or full-memory test.
- **CPU:** runs a short all-core workload and estimates performance drop over the test interval. Treat this as a rough heuristic, not a benchmark.
- **Battery:** estimates health from full-charge capacity compared with design capacity. Desktops or batteries without reported capacity are marked unavailable.
- **Display:** fills the primary display with color and checkerboard patterns for visual review. Press **Space** to advance or **Escape** to cancel.
- **Keyboard:** highlights detected keys in a visual layout. Windows On-Screen Keyboard is opened for reference; its input may count, so it cannot prove that a physical key works. The user can report undetected keys.
- **Mouse and touchpad:** guides separate movement-and-click checks for a mouse and built-in touchpad. The user identifies which device is being tested; Windows pointer events do not identify the physical device.

## Requirements

### To run a published program

- A supported Windows PC matching the executable's architecture (see [Portable publishing](#portable-publishing)).
- No separate .NET runtime or SDK installation is required for the self-contained published executables.
- The program requests administrator permission at startup. Some storage reliability information may be unavailable without elevation.
- Interactive checks require a signed-in Windows desktop session. The display, keyboard, and pointer checks are user-guided and cannot run unattended.

The app uses Windows Management Instrumentation (WMI) and Windows Forms and is Windows-only. A self-contained executable bundles .NET, but native components may be extracted to the user's temporary directory when it starts; that directory must be writable.

### To build from source

- Windows and the .NET 10 SDK (or Visual Studio with the .NET 10 workload).
- Git, if cloning the repository.

## Run from source

Run these commands from the repository root in PowerShell:

```powershell
dotnet restore .\PcCheck.slnx
dotnet build .\PcCheck.slnx -c Release
dotnet run --project .\src\PcCheck.Cli\PcCheck.Cli.csproj
```

To skip the final “Press any key” pause:

```powershell
dotnet run --project .\src\PcCheck.Cli\PcCheck.Cli.csproj -- --no-pause
```

The program runs the automatic checks first, then opens the interactive checks, and finally prints the results and overall score. The app manifest requests elevation, so Windows may show a UAC prompt. When debugging in Visual Studio, start Visual Studio elevated if the diagnostics need administrator access.

## Portable publishing

The repository includes self-contained, single-file publish profiles. Publish on a development machine with the .NET 10 SDK, then copy the resulting `pcheck.exe` to the target PC. The target does not need .NET installed.

| Profile | Runtime ID | Target PCs |
| --- | --- | --- |
| `WinX86` | `win-x86` | 32-bit Intel/AMD Windows; also runs on 64-bit Intel/AMD Windows under WOW64 |
| `WinX64` | `win-x64` | 64-bit Intel/AMD Windows |
| `WinArm64` | `win-arm64` | Windows on ARM64 |

Publish one architecture at a time from the repository root:

```powershell
dotnet publish .\src\PcCheck.Cli\PcCheck.Cli.csproj -p:PublishProfile=WinX86
dotnet publish .\src\PcCheck.Cli\PcCheck.Cli.csproj -p:PublishProfile=WinX64
dotnet publish .\src\PcCheck.Cli\PcCheck.Cli.csproj -p:PublishProfile=WinArm64
```

Each executable is placed in its corresponding folder:

```text
src\PcCheck.Cli\bin\Release\net10.0-windows\win-x86\publish\pcheck.exe
src\PcCheck.Cli\bin\Release\net10.0-windows\win-x64\publish\pcheck.exe
src\PcCheck.Cli\bin\Release\net10.0-windows\win-arm64\publish\pcheck.exe
```

Copy the `pcheck.exe` for the target architecture. There is no single native executable for every processor architecture. For most modern Intel/AMD PCs, choose x64; choose x86 for 32-bit Windows; choose ARM64 for ARM-based Windows PCs. A publish must be repeated when the app or its bundled .NET runtime needs updating.

Alternatively, in Visual Studio, right-click **PcCheck.Cli**, choose **Publish**, select the required profile, and publish. The profiles are `WinX86`, `WinX64`, and `WinArm64`.

## Understanding results

Each diagnostic produces a score from 0 to 100. The overall score is the weighted average of tests that were not skipped. Current weights are:

| Test | Weight |
| --- | ---: |
| Storage | 4 |
| CPU, RAM, Battery | 2 each |
| Display, Keyboard, Mouse / Touchpad | 1 each |

Skipped tests are excluded from the overall score. Grades are **A** (90–100), **B** (75–89), **C** (60–74), **D** (40–59), and **F** (0–39). The color bands are green (80–100), yellow (50–79), and red (0–49).

These are quick screening heuristics, not certified hardware tests or guarantees of reliability. Results depend on what Windows and the hardware vendor expose through WMI. In particular, the RAM check only tests a small allocated buffer, and the CPU score is not a standardized performance measurement.

## Privacy and troubleshooting

- BIOS serial number and device information are displayed locally; avoid sharing screenshots that expose them. The program does not save a report file.
- If a component's WMI data is missing or inaccessible, its check may be unavailable or have limited details. Administrator access can improve access to storage reliability data.
- If Windows On-Screen Keyboard cannot be opened, the keyboard check can still be performed with the physical keyboard.
- Unsigned executables may trigger a Windows SmartScreen warning. Only run builds you trust.
