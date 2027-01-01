# ResolutionTray

A portable Windows tray utility for choosing display modes. The main monitor menu offers 1920 x 1080 and 1440 x 1080 with available refresh rates. Other attached monitors have their own resolution and refresh-rate menus. Monitor names come from Windows when available.

Available modes depend on the display, graphics driver and Windows configuration. The app does not create custom timings or guarantee that a given mode will work on every system.

## Install and use

Download `ResolutionTray.exe` and `SHA256SUMS.txt` from the latest release. The executable is unsigned. Compare its SHA-256 with the checksum before running it. Keep Windows security protections enabled.

Run the executable and right-click its notification-area icon. Choose a monitor, resolution and refresh rate.

After a change, confirm it in the dialog. If not confirmed within 15 seconds, the app attempts to restore the prior layout. A crash, driver failure or disconnected display can prevent restoration; know how to recover through Windows display settings or Safe Mode.

Previously confirmed primary modes may skip the prompt during the same session. Mirrored primary displays are unsupported. The screenshots below show the earlier v1.0.0 interface.

![Earlier tray menu](menu.png)

![Earlier confirmation dialog](confirm.png)

## Start with Windows

In builds from this source, open the tray menu and select **Start with Windows**. Select it again to remove the shortcut. The check mark means the shortcut points to this copy. Windows can separately disable startup in **Task Manager → Startup apps**.

For older versions without the menu option, save [Enable-ResolutionTray.cmd](Enable-ResolutionTray.cmd) beside your verified `ResolutionTray.exe` and double-click the helper once. If it finds a shortcut to an older copy, review both paths and type `YES` to switch. To undo, open `shell:startup` in File Explorer and remove the ResolutionTray shortcut.

Both methods use the same `ResolutionTray.lnk` in your Windows account’s Startup folder. Keep the executable in a permanent location. If you move it, enable startup again from the new location. At sign-in, the app opens in the tray and leaves your display mode unchanged.

## Compatibility and testing

Designed for Windows 11 x64 with .NET Framework 4.8 or later. Primary and secondary switching were reported working on one setup; primary rollback was reported working on an earlier build. Multi-monitor rollback was not independently verified. Compatibility is not universal.

## Privacy and build

The app runs offline, with no telemetry, ads, remote access or automatic updates. It uses Windows display APIs and does not edit NVIDIA profiles. A checksum verifies file consistency, not publisher identity.

To build from source on 64-bit Windows, run `.\Build.ps1` in a clean source folder with a PowerShell configuration that permits local scripts. It uses the installed 64-bit .NET Framework C# compiler and downloads no packages. The equivalent compiler command succeeded in a clean copy; the script itself was not run because the local execution policy blocked it. Byte-identical output is not claimed.


To uninstall, return to a preferred mode, choose Exit, remove any startup shortcut and delete the executable.

[Latest release](https://github.com/ckcodybankx/ResolutionTray/releases/latest) | [Zero-Clause BSD license](LICENSE)
