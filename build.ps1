# Builds Second Taskbar Clock with the C# compiler that ships with Windows (.NET Framework 4.8).
# No SDK or download needed.   Usage:  .\build.ps1          -> bin\SecondTaskbarClock.exe
#                                      .\build.ps1 -Test    -> also builds and runs the core tests
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw   = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc  = "$fw\csc.exe"
if (-not (Test-Path $csc)) { throw "C# compiler not found: $csc" }

$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
          "$fw\WPF\UIAutomationClient.dll", "$fw\WPF\UIAutomationTypes.dll", "$fw\WPF\WindowsBase.dll") |
        ForEach-Object { "/r:$_" }

$core = Get-ChildItem "$root\src\Core\*.cs" | ForEach-Object FullName
$all  = Get-ChildItem "$root\src" -Recurse -Filter *.cs | ForEach-Object FullName

& $csc /nologo /codepage:65001 /optimize+ /platform:anycpu /target:winexe `
    "/win32manifest:$root\src\app.manifest" "/out:$bin\SecondTaskbarClock.exe" @refs @all
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $bin\SecondTaskbarClock.exe"

if ($Test) {
    & $csc /nologo /codepage:65001 /optimize+ /target:exe "/out:$bin\CoreTests.exe" @core "$root\tests\CoreTests.cs"
    if ($LASTEXITCODE -ne 0) { throw "Test build failed." }
    [Console]::OutputEncoding = [Text.Encoding]::UTF8
    & "$bin\CoreTests.exe"
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}
