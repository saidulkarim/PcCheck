# bHiVE PC Checker

A Windows command-line utility for quick PC hardware and system checks. It displays system information, runs automatic diagnostics, guides you through interactive display/keyboard/pointer checks, and calculates a weighted overall score.

## Download

[Download the latest release](https://github.com/saidulkarim/PcCheck/releases) (currently **v1.0.1 pre-release**). Choose the executable that matches the target PC's architecture.

## Features

- **System information:** computer model, motherboard, BIOS version and serial number, graphics adapters and display resolution, and Windows version.
- **Storage:** checks reported health and available reliability data for internal disks. USB disks are excluded.
- **Hardware consistency:** compares Windows, SMBIOS, WMI, and CPU-reported hardware names and capacities, including PCI identifiers where available. It is informational and cannot prove that hardware is genuine.
- **Storage capacity verification:** optionally writes and verifies a temporary file on a selected fixed or removable volume to check the tested amount of free space. It does not write raw sectors or overwrite existing files.
- **RAM:** reports installed memory and runs a small managed-memory pattern check. This is not a replacement for a bootable or full-memory test.
- **CPU:** runs a short all-core workload and estimates performance drop over the test interval. Treat this as a rough heuristic, not a benchmark.
- **Battery:** estimates health from full-charge capacity compared with design capacity. Desktops or batteries without reported capacity are marked unavailable.
- **Wi-Fi:** reports signal quality and receive/transmit link rates for connected wireless interfaces. It does not show or save the SSID and is informational only, not part of the overall score.
- **Camera:** opens the Windows Camera app for a user-guided live-preview check. You may optionally take a photo or short video there; PcCheck itself does not access or save media. The Camera app may save captures to Camera Roll.
- **Audio output:** plays short, low-level tones through the left channel, right channel, and both channels, asking you to confirm each. Adjust system volume to a comfortable level before playing.
- **Display:** fills the primary display with color and checkerboard patterns for visual review. Press **Space** to advance or **Escape** to cancel.
- **Keyboard:** highlights detected keys in a visual layout. Windows On-Screen Keyboard is opened for reference; its input may count, so it cannot prove that a physical key works. The user can report undetected keys.
- **Mouse and touchpad:** guides separate movement-and-click checks for a mouse and built-in touchpad. The user identifies which device is being tested; Windows pointer events do not identify the physical device.

## Requirements

### To run a published program

- A supported Windows PC matching the executable's architecture (see [Portable publishing](#portable-publishing)).
- No separate .NET runtime or SDK installation is required for the self-contained published executables.
- The program requests administrator permission at startup. Some storage reliability information may be unavailable without elevation.
- Interactive checks require a signed-in Windows desktop session. Camera, display, keyboard, audio, and pointer checks are user-guided and cannot run unattended.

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

The program runs the automatic checks first, then opens the interactive checks, and finally prints the results and overall score. The storage capacity verification is optional and requires explicit confirmation. The app manifest requests elevation, so Windows may show a UAC prompt. When debugging in Visual Studio, start Visual Studio elevated if the diagnostics need administrator access.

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
| Camera, Display, Keyboard, Audio Output, Mouse / Touchpad | 1 each |
| Wi-Fi, Hardware consistency | Informational; excluded |
| Storage capacity verification | 2 (unless skipped) |

Skipped tests are excluded from the overall score. Grades are **A** (90–100), **B** (75–89), **C** (60–74), **D** (40–59), and **F** (0–39). The color bands are green (80–100), yellow (50–79), and red (0–49).

These are quick screening heuristics, not certified hardware tests or guarantees of reliability. Results depend on what Windows and the hardware vendor expose through WMI/firmware. A discrepancy in the hardware consistency report is a reason to investigate, not proof of counterfeiting; virtualization, firmware, drivers, memory reservations, or differing measurement definitions can explain differences. Software-reported information can be spoofed, so it cannot establish authenticity. The RAM check only tests a small allocated buffer, the CPU score is not a standardized performance measurement, and Wi-Fi quality depends on the access point and environment rather than only the PC.

The storage capacity test checks only the user-selected amount of free space, not the entire drive unless the full usable capacity is tested. It leaves at least 1 GiB or 5% of the currently available free space (whichever is larger), requires additional space for the temporary file, and can take a long time and generate substantial writes. The temporary file is automatically deleted when the test ends; if Windows, the storage device, or the process fails unexpectedly, check the selected volume for a leftover `PcCheck.CapacityTest.*.tmp` file. A successful test is not a guarantee of long-term drive health or authenticity.

## Privacy and troubleshooting

- BIOS serial number and device information are displayed locally; avoid sharing screenshots that expose them. The program does not save a report file.
- PcCheck does not capture or save camera media. If you choose to capture in the Windows Camera app, that app may save it to your Camera Roll. The Wi-Fi check does not display or save the SSID.
- If a component's WMI data is missing or inaccessible, its check may be unavailable or have limited details. Administrator access can improve access to storage reliability data.
- If the Windows Camera app is unavailable or camera access is blocked by Windows privacy settings, the camera check may be skipped or fail. Camera and audio outcomes require user confirmation.
- If Windows On-Screen Keyboard cannot be opened, the keyboard check can still be performed with the physical keyboard.
- Unsigned executables may trigger a Windows SmartScreen warning. Only run builds you trust.
