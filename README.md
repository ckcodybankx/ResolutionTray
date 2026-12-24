# ResolutionTray

Switch your primary Windows display between **1920 × 1080** and **1440 × 1080** from the notification area. ResolutionTray changes the desktop size while keeping the existing monitor signal and refresh rate. It runs offline without a console window.

[Get the latest release](https://github.com/ckcodybankx/ResolutionTray/releases/latest) · [Build from source](#build-from-source) · [Privacy](#privacy-and-security) · [0BSD](LICENSE)

## Install

1. Download **ResolutionTray.exe** and **SHA256SUMS.txt** from the same release. The portable executable is **unsigned**.
2. Open PowerShell in your download folder. Run `Get-FileHash .\ResolutionTray.exe -Algorithm SHA256` and compare the result to the executable entry in the checksum file. Stop if they differ. Leave Windows security protections on.
3. Move the executable to a permanent folder in your Windows account. Double-click it. Look beside the clock or under the hidden icons arrow for a white monitor with a turquoise double arrow.
4. To launch at sign-in, create a shortcut to the executable, press **Win + R**, open `shell:startup` and place the shortcut there. The portable app does not register itself.

## Controls

| Action | Result |
| --- | --- |
| Left-click | Toggle between the two desktop sizes. From another width, select 1440 × 1080. |
| Right-click | Choose either size or Exit. Exiting leaves the active mode in place. |
| Keep | Confirm a working mode for the rest of the current app session. |
| Revert or wait 15 seconds | Attempt to restore the previous display layout. |

![Right-click menu with both resolutions and Exit](menu.png)

![First-use confirmation dialog showing a 60 Hz example](confirm.png)

On first use of each target, the screen switches before the confirmation appears. Future switches to a confirmed mode skip the prompt. The screenshots show the actual Windows Forms controls rendered in a local UI test. The refresh rate in the example is illustrative.

## Compatibility and recovery

Designed for Windows 11 x64 with .NET Framework 4.8 or later. Use an extended desktop or a single primary display. Mirroring the primary is unsupported. A 1920 × 1080 monitor signal with driver support for full-panel scaling is recommended. The menu labels describe the intended 1080p setup. Actual scaling depends on your hardware.

ResolutionTray queries active paths with QueryDisplayConfig. It asks Windows to validate the current layout and the requested one before switching. It retains the target signal and requests temporary full-panel scaling when going from identity scaling at 1920 to a 1440-wide desktop. It does not create custom timings, edit NVIDIA profiles or save a new Windows display configuration.

After switching, it checks desktop size, pixel format, position, rotation, signal size and rational refresh rates across active paths. Scaling is checked where it affects the image. If verification fails, the app attempts restoration up to three times. A driver failure, app crash, or unresponsive UI can prevent rollback. Once a mode is confirmed, a blank screen that Windows reports as valid will not start a new timer.

- **Windows rejects a mode** — Close exclusive full-screen games and check the monitor signal, driver scaling and display layout. A monitor immediately to the right can prevent the primary from expanding without overlap. The app will not lower the refresh rate to force a switch.
- **Unexpected scaling** — Check your existing GPU scaling profile. Restart ResolutionTray after connecting or replacing displays to clear confirmations.
- **Blank screen** — Wait for the first-use timer. If necessary, use another display to open Windows Display settings or restart Windows to reload saved settings.
- **No icon** — Check hidden icons and Startup apps. If you moved the executable, recreate its shortcut.

## Privacy and security

No network client, server, remote control, updates, analytics, advertisements, personal file scanning, screen capture, keyboard hooks or clipboard monitoring. The app reads display configuration and its own icon, responds to its own controls, and keeps confirmations in memory. It requires no administrator privileges. It uses Windows User32 and .NET Framework libraries only.

This is a normal desktop process with your account's permissions. Windows and security products may independently scan or log it. A checksum verifies byte consistency against the published value. It cannot authenticate the publisher if the distribution channel is compromised.

## Build from source

Extract the source ZIP into a clean folder. Use 64-bit PowerShell 7.7.0 with bundled Roslyn 5.9.0.0 on Windows. The build reads the supplied icon and local .NET Framework assemblies. It downloads no packages. From that folder run

```powershell
./Build.ps1
Get-FileHash ./ResolutionTray.exe -Algorithm SHA256
```

The build uses deterministic release compilation and normalizes source line endings. For byte-identical results use the same compiler, icon and framework reference files. The v1.0.0 build used mscorlib and System 4.8.10011.0, System.Core 4.8.10008.0, and System.Drawing and System.Windows.Forms 4.8.10001.0. Icon.ps1 is an optional design tool. Regenerating the icon can change the hash.

## Uninstall

Switch back to your preferred resolution and choose **Exit**. Remove the ResolutionTray shortcut from `shell:startup` and delete the executable. There is no service or settings database.

## License

[Zero-Clause BSD (0BSD)](LICENSE). You may use, modify and redistribute this software.
