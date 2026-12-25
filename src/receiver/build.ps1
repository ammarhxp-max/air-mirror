<#
.SYNOPSIS
  Builds airmirror-receiver.exe and gathers the DLLs it needs into one folder.

.DESCRIPTION
  Prerequisite: sidecars\uxplay\build-uxplay.ps1 has been run (it fetches the pinned UxPlay source and builds its
  static protocol libraries with MSYS2). The link line mirrors the one CMake used for uxplay.exe, minus every
  GStreamer library: the protocol library itself does not need GStreamer.

  Output: src\receiver\out\airmirror-receiver.exe plus libplist, libcrypto and the MinGW runtime DLLs next to it.
#>
[CmdletBinding()]
param([string]$Msys2Root = 'C:\msys64', [string]$OutDir)

$ErrorActionPreference = 'Stop'
$here  = $PSScriptRoot
$root  = Split-Path (Split-Path $here)
$uxsrc = Join-Path $root 'sidecars\uxplay\src'
$uxbld = Join-Path $root 'sidecars\uxplay\build'
if (-not $OutDir) { $OutDir = Join-Path $here 'out' }
$bash  = Join-Path $Msys2Root 'usr\bin\bash.exe'

foreach ($p in @($bash, (Join-Path $uxbld 'lib\libairplay.a'))) {
    if (-not (Test-Path $p)) { throw "Missing $p. Run sidecars\uxplay\build-uxplay.ps1 first." }
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function ConvertTo-MsysPath([string]$WinPath) { '/' + $WinPath.Substring(0, 1).ToLower() + $WinPath.Substring(2).Replace('\', '/') }
$s = ConvertTo-MsysPath $uxsrc; $b = ConvertTo-MsysPath $uxbld; $h = ConvertTo-MsysPath $here; $o = ConvertTo-MsysPath $OutDir

$cmd = "gcc -O2 -s -Wall -Wextra -Wno-unused-parameter -I'$h' -I'$s/lib' -o '$o/airmirror-receiver.exe' '$h/airmirror-receiver.c' " +
       "'$b/lib/libairplay.a' -lpthread '$b/lib/playfair/libplayfair.a' '$b/lib/fairplay_v2/libfairplay_v2.a' " +
       "'$b/lib/mdnsd/libdnssd.a' '$b/lib/llhttp/libllhttp.a' -lwsock32 -liphlpapi -lws2_32 -lbcrypt " +
       "-lplist-2.0 -lcrypto"
$env:MSYSTEM = 'UCRT64'; $env:CHERE_INVOKING = '1'
Write-Host ">> $cmd" -ForegroundColor Cyan
& $bash -lc $cmd
if ($LASTEXITCODE -ne 0) { throw "compile failed (exit $LASTEXITCODE)" }

# Copy the DLLs the program loads, found with ldd, skipping Windows' own.
$ldd = & $bash -lc "export PATH=/ucrt64/bin:`$PATH; ldd '$o/airmirror-receiver.exe'" | Where-Object { $_ -match 'ucrt64' }
foreach ($line in $ldd) {
    if ($line -match '=>\s+(/\S+\.dll)') {
        $win = (Join-Path $Msys2Root ($Matches[1].TrimStart('/') -replace '/', '\'))
        if (Test-Path $win) { Copy-Item $win $OutDir -Force; Write-Host "  + $(Split-Path $win -Leaf)" }
    }
}
Write-Host "Built $OutDir\airmirror-receiver.exe" -ForegroundColor Green
