# Build with the .NET Framework compiler included with Windows.
$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$output = Join-Path $env:LOCALAPPDATA 'PiStation\bin'
New-Item -ItemType Directory -Force $output | Out-Null
& $compiler /nologo /target:winexe "/win32icon:$PSScriptRoot\antenna.ico" /codepage:65001 /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll "/out:$output\base-station.exe" "$PSScriptRoot\BaseStation.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
Copy-Item "$output\base-station.exe" ([Environment]::GetFolderPath('Desktop') + '\Base Station.exe')
