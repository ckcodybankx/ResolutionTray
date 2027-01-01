@echo off
setlocal
rem SPDX-License-Identifier: 0BSD
rem Keep this file next to your verified copy of ResolutionTray.exe.
set "RT_APP=%~dp0ResolutionTray.exe"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference = 'Stop'; try {" ^
  "$app = $env:RT_APP; if (!(Test-Path -LiteralPath $app -PathType Leaf)) { throw 'Place this file next to ResolutionTray.exe first.' };" ^
  "$folder = [Environment]::GetFolderPath('Startup'); if (!$folder) { throw 'Startup folder unavailable.' };" ^
  "$path = Join-Path $folder 'ResolutionTray.lnk'; $ws = New-Object -ComObject WScript.Shell; $link = $ws.CreateShortcut($path);" ^
  "if (Test-Path -LiteralPath $path) {" ^
  "  if (((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -or $link.Arguments -or [IO.Path]::GetFileName($link.TargetPath) -ne 'ResolutionTray.exe') { throw 'Unexpected shortcut. Check ResolutionTray.lnk in shell:startup. No changes made.' };" ^
  "  if ($link.TargetPath -ne $app) { Write-Host 'Current target:' $link.TargetPath; Write-Host 'New target:' $app; Write-Host 'Type YES and press Enter to replace the old shortcut.'; if ([Console]::ReadLine() -ne 'YES') { throw 'No changes made.' } }" ^
  "}; $link.TargetPath = $app; $link.WorkingDirectory = [IO.Path]::GetDirectoryName($app); $link.Save();" ^
  "$saved = $ws.CreateShortcut($path); if ($saved.TargetPath -ne $app -or $saved.Arguments) { throw 'Could not verify the shortcut.' };" ^
  "Write-Host 'Startup shortcut verified for' $app; Write-Host 'If disabled in Task Manager, enable ResolutionTray under Startup apps.';" ^
  "} catch { Write-Host $_.Exception.Message; exit 1 }"
if errorlevel 1 (
  pause
  exit /b 1
)
pause
exit /b 0
