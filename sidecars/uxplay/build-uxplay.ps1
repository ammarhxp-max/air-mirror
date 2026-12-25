<#
.SYNOPSIS
  Builds uxplay.exe (AirPlay mirroring receiver) for Windows from a pinned upstream commit.

.DESCRIPTION
  UxPlay (GPL-3.0, https://github.com/FDH2/UxPlay) ships no official Windows binaries, so we build it
  from source with MSYS2 (UCRT64), following the "Building UxPlay on Microsoft Windows" section of
  its README. The pinned commit is on master (v1.74 experimental), which has a built-in mDNS
  responder, so Apple's Bonjour SDK is NOT needed.

  Prerequisite (one time):   winget install --id MSYS2.MSYS2 -e
  Usage:                     powershell -NoProfile -ExecutionPolicy Bypass -File .\build-uxplay.ps1

  Output: sidecars\uxplay\build\uxplay.exe  (needs MSYS2's ucrt64\bin on PATH to run)
#>
[CmdletBinding()]
param(
    [string]$Msys2Root    = 'C:\msys64',
    # Pinned so builds are reproducible. Bump deliberately after testing.
    [string]$UxPlayCommit = '0555e0e3a8e910443940a5be53c42fcaa813341c',
    [switch]$SkipPackages
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$src  = Join-Path $here 'src'
$bash = Join-Path $Msys2Root 'usr\bin\bash.exe'

if (-not (Test-Path $bash)) {
    throw "MSYS2 not found at '$Msys2Root'. Install it first:  winget install --id MSYS2.MSYS2 -e"
}

function Invoke-Msys {
    param([Parameter(Mandatory)][string]$Command, [switch]$IgnoreExit)
    $env:MSYSTEM = 'UCRT64'      # use the UCRT64 toolchain
    $env:CHERE_INVOKING = '1'    # keep the working directory
    Write-Host ">> $Command" -ForegroundColor Cyan
    & $bash -lc $Command
    if (-not $IgnoreExit -and $LASTEXITCODE -ne 0) {
        throw "MSYS2 command failed (exit $LASTEXITCODE): $Command"
    }
}

if (-not $SkipPackages) {
    # MSYS2 may need a second pass after it updates its own runtime; the first pass can end early.
    Invoke-Msys 'pacman --noconfirm -Syuu' -IgnoreExit
    Invoke-Msys 'pacman --noconfirm -Syuu'

    # Package list taken from the UxPlay README (Windows section) plus its build tools.
    $pkgs = @(
        'cmake', 'ninja', 'gcc', 'pkgconf', 'openssl', 'libplist',
        'gstreamer', 'gst-plugins-base', 'gst-plugins-good', 'gst-plugins-bad', 'gst-libav'
    ) | ForEach-Object { "mingw-w64-ucrt-x86_64-$_" }
    Invoke-Msys ("pacman --noconfirm --needed -S " + ($pkgs -join ' '))
}

# Fetch the source at the pinned commit (Windows git; the folder is git-ignored).
if (-not (Test-Path (Join-Path $src '.git'))) {
    git clone https://github.com/FDH2/UxPlay $src
    if ($LASTEXITCODE -ne 0) { throw 'git clone failed' }
}
git -C $src fetch --quiet origin
git -C $src checkout --quiet $UxPlayCommit
if ($LASTEXITCODE -ne 0) { throw "Could not check out commit $UxPlayCommit" }
Write-Host "UxPlay source at $(git -C $src rev-parse --short HEAD)" -ForegroundColor Green

# Configure + build with Ninja.
# Windows PowerShell 5.1 mangles nested double quotes when calling native programs, so the paths
# are converted to MSYS form (C:\a b\c -> /c/a b/c) here and wrapped in single quotes for bash.
function ConvertTo-MsysPath([string]$WinPath) {
    '/' + $WinPath.Substring(0, 1).ToLower() + $WinPath.Substring(2).Replace('\', '/')
}
$msysSrc   = ConvertTo-MsysPath $src
$msysBuild = ConvertTo-MsysPath (Join-Path $here 'build')
Invoke-Msys "cmake -S '$msysSrc' -B '$msysBuild' -G Ninja -DCMAKE_BUILD_TYPE=Release"
Invoke-Msys "cmake --build '$msysBuild'"

$exe = Join-Path $here 'build\uxplay.exe'
if (-not (Test-Path $exe)) { throw "Build finished but $exe was not produced." }
Write-Host "Built: $exe" -ForegroundColor Green
