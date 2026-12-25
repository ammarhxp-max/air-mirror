<#
.SYNOPSIS
  Builds a self-contained Air Mirror folder (no .NET install needed on the target PC) in dist\AirMirror.

.DESCRIPTION
  Layout produced:
    dist\AirMirror\AirMirror.exe          the app
    dist\AirMirror\AirMirror.Helper.exe   the elevated helper (only ever started on request, with Windows' own prompt)
    dist\AirMirror\ui\                    the window's pages
    dist\AirMirror\receiver\              airmirror-receiver.exe and its DLLs

  Prerequisite: the receiver has been built (sidecars\uxplay\build-uxplay.ps1, then src\receiver\build.ps1).
  Add -SelfTest to start the published app once in its built-in self-test mode (no phone, no system changes).
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out  = Join-Path $root 'dist\AirMirror'
$recv = Join-Path $root 'src\receiver\out'

$need = 'airmirror-receiver.exe', 'libcrypto-4-x64.dll', 'libplist-2.0.dll', 'libwinpthread-1.dll'
foreach ($f in $need) {
    if (-not (Test-Path (Join-Path $recv $f))) { throw "Missing $f in $recv. Build the receiver first: sidecars\uxplay\build-uxplay.ps1, then src\receiver\build.ps1." }
}

# Start from an empty folder, but only ever delete inside this repository's dist\ folder.
if (Test-Path $out) {
    if (-not ((Resolve-Path $out).Path.StartsWith((Join-Path $root 'dist'), [StringComparison]::OrdinalIgnoreCase))) { throw "Refusing to clear $out" }
    Remove-Item $out -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $out | Out-Null

foreach ($proj in 'src\AirMirror.App', 'src\AirMirror.Helper') {
    dotnet publish (Join-Path $root $proj) -c $Configuration -r $Runtime --self-contained true -o $out --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $proj" }
}

# The receiver goes in a folder of its own so its DLLs never mix with the app's.
$recvOut = Join-Path $out 'receiver'
New-Item -ItemType Directory -Force -Path $recvOut | Out-Null
foreach ($f in $need) { Copy-Item (Join-Path $recv $f) $recvOut -Force }

# The licence travels with every copy of the app.
Copy-Item (Join-Path $root 'LICENSE') $out -Force
Copy-Item (Join-Path $root 'docs\THIRD-PARTY.md') $out -Force

foreach ($p in 'AirMirror.exe', 'AirMirror.Helper.exe', 'ui\index.html', 'ui\app.js', 'ui\app.css', 'ui\hero.js', 'receiver\airmirror-receiver.exe', 'LICENSE', 'THIRD-PARTY.md') {
    if (-not (Test-Path (Join-Path $out $p))) { throw "Publish is incomplete: $p is missing." }
}
$mb = [math]::Round(((Get-ChildItem $out -Recurse -File | Measure-Object Length -Sum).Sum) / 1MB, 1)
Write-Host "Published to $out ($mb MB)" -ForegroundColor Green

if ($SelfTest) {
    $result = Join-Path ([IO.Path]::GetTempPath()) 'air-mirror-publish-selftest.txt'
    Remove-Item $result -ErrorAction SilentlyContinue
    $p = Start-Process -FilePath (Join-Path $out 'AirMirror.exe') -ArgumentList '--self-test', $result -PassThru
    if (-not $p.WaitForExit(90000)) { Stop-Process -Id $p.Id -Force; throw 'Self-test timed out.' }
    if (Test-Path $result) { Get-Content $result }
    if ($p.ExitCode -ne 0) { throw "Self-test failed (exit $($p.ExitCode))." }
    Write-Host 'Self-test passed on the published build.' -ForegroundColor Green
}
