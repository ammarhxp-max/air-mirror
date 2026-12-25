# Air Mirror

Mirror an iPhone to a Windows 11 PC over your own Wi-Fi, using AirPlay. No cable, no account, nothing leaves your network.

"Air Mirror" is a **working title**. The name may belong to someone else as a trademark, so it is not cleared for public release.

## What it does, and what it can't

- Shows the iPhone's screen in its own window on the PC, with full screen on F11.
- Works wirelessly through AirPlay's Screen Mirroring, with a PIN shown in the app.
- Walks you through the few Windows settings it needs, asks before changing any of them, and can undo each one.
- **View only.** AirPlay has no way to send touches or keys back to the iPhone, so you can't control the phone from the PC. This is a limit of AirPlay, not of the app.
- **No sound yet.** The receiver discards the audio, so the iPhone is silent while mirroring.
- Windows and iPhone must be on the same network. Guest networks and VPNs often break this.

## Status: read this before you rely on it

| Part | State |
|---|---|
| Interface, setup steps, error screens | Built. Self-test passes (see below). |
| Windows checks (network type, firewall rule, ports, files, video decoder) | Built. Read-only checks were run on a real PC. |
| Elevated helper (switch one network to Private, add or remove one firewall rule) | Built and unit-tested for what it accepts. **Never yet run with a real administrator prompt.** |
| AirPlay receiver program (from UxPlay's library) | Built. Starts, loads its DLLs and exits cleanly. **The new receiver has not yet been run with the phone.** |
| Video decoder (Windows' built-in H.264) | Built. Matches an ffmpeg reference on a **synthetic** clip. Not yet tried on a real iPhone stream in this app. |
| Full path with a real iPhone | **Not tested with this app.** An earlier prototype paired with the phone and received its video stream, but how the picture looked was never confirmed. |
| Latency | **Not measured.** |
| Wrong-PIN refusal, sleep/wake recovery, Wi-Fi drop recovery | Logic is unit-tested against stand-ins. Not tried with a real phone. |
| Installer, code signing, GitHub Actions | Written but **never built or run**. |

## Try it

You need Windows 11 and the receiver built once (needs MSYS2, `winget install MSYS2.MSYS2`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\sidecars\uxplay\build-uxplay.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\receiver\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\publish.ps1 -SelfTest
.\Start-Air-Mirror.cmd
```

`publish.ps1` makes `dist\AirMirror`, a self-contained folder (about 140 MB, no .NET install needed), then starts it once in self-test mode.

On first run: **Get Started**, then follow the steps. Two of them ask Windows for administrator approval, and each one explains first what it will change:

1. Set this network to **Private** (only if it isn't already).
2. Add **one firewall rule** for Air Mirror's receiver only: Private networks, local network only. The firewall stays on.

Then press **Start**, open Control Center on the iPhone, tap Screen Mirroring, choose "Air Mirror", and type the PIN shown on the PC.

## Your PC, your control

- Nothing runs with administrator rights except the helper, and only when you press a button that says so. Windows shows its own approval prompt each time.
- Everything Air Mirror changes is listed under **Network changes**, each with an undo.
- The only things stored are in `%LOCALAPPDATA%\Air Mirror`: whether setup is done, and what to undo. No PIN, phone name, address or key is stored. The log has none of those either.
- See [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) if something doesn't work.

## Tests

```powershell
dotnet test AirMirror.sln
```

96 tests, all passing at the last run. They cover the screen flow against stand-ins for the receiver, Windows and the phone, the receiver's data protocol, the helper's accepted commands, the decoder, and process handling. Tests that need ffmpeg or the built receiver skip themselves when those are missing.

The app also has a self-test: `AirMirror.exe --self-test result.txt` opens the window against a throw-away data folder, checks that it draws and that a button press travels through the app and back, checks the picture window with a synthetic gradient, writes the results and exits. It never starts the receiver or changes the PC.

**Tests passing does not mean mirroring works on your phone.** Only a real run with the phone shows that.

## Layout

```
src/AirMirror.Core        screen flow, receiver handling, decoder, settings, log
src/AirMirror.Platform    Windows network type, firewall rules, ports, the helper's command language
src/AirMirror.Helper      the small elevated program (three actions only)
src/AirMirror.App         the window (WPF + WebView2) and the picture window; ui\ holds the pages
src/receiver              the AirPlay receiver program (C, built with MSYS2)
sidecars/uxplay           fetches and builds the pinned UxPlay library (source is not committed)
tests/AirMirror.Tests     unit tests
scripts/publish.ps1       builds dist\AirMirror
installer/                Inno Setup script (unbuilt)
docs/                     troubleshooting, third-party notices, blueprint, design preview
```

## Licence

Not chosen yet. See [LICENSE](LICENSE) and [docs/THIRD-PARTY.md](docs/THIRD-PARTY.md). GPL-3.0 is proposed because the receiver includes GPL-3.0 code.
