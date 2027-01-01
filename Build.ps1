$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:x64 "/out:$PSScriptRoot\ResolutionTray.exe" "/win32icon:$PSScriptRoot\ResolutionTray.ico" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll "$PSScriptRoot\ResolutionTray.cs" "$PSScriptRoot\CustomMode.cs" "$PSScriptRoot\Startup.cs"
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed with exit code $LASTEXITCODE" }
Get-FileHash "$PSScriptRoot\ResolutionTray.exe" -Algorithm SHA256
