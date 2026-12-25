# Air Mirror

Mirror an iPhone to a Windows 11 PC over your own Wi-Fi, using AirPlay. No cable, no account, nothing leaves your network.

"Air Mirror" is a **working title**. The name has not been cleared and may belong to someone else as a trademark.

## What it does, and what it can't

- Shows the iPhone's screen in its own window on the PC, with full screen on F11.
- Works wirelessly through AirPlay's Screen Mirroring, with a PIN shown in the app.
- Walks you through the few Windows settings it needs, asks before changing any of them, and can undo each one.
- **View only.** AirPlay has no way to send touches or keys back to the iPhone, so you can't control the phone from the PC. This is a limit of AirPlay, not of the app.
- **No sound yet.** The receiver discards the audio, so the iPhone is silent while mirroring.
- Windows and iPhone must be on the same network. Guest networks and VPNs often break this.

## Status: read this before you rely on it

First run with a real phone: 25 December 2026, iPhone 11 on iOS 27, Windows 11 Pro.

| Part | State |
|---|---|
| Setup: switch the network to Private, add the firewall rule | **Worked**, each behind Windows' own approval prompt. |
| Pairing by PIN and mirroring | **Worked** in three sessions: H.264 500x1080, picture about half a second after the PIN was accepted. The longest session was 78 seconds. |
| Ending a session | **Worked** both ways: closing the picture window disconnects, and the app returns to waiting when the phone ends it. |
| Sleep and wake | The app showed a false Public-network warning, because Windows lists a network as Public while still recognising it. **Fixed** and covered by tests, not yet retried on a real sleep. |
| Interface, setup steps, error screens | Built. Self-test passes (see below). |
| Undo buttons (remove the rule, set Public again) | Built and unit-tested. Not yet run. |
| Latency | **Not measured.** |
| Long sessions, Wi-Fi drop recovery, wrong-PIN refusal | Not tried with a real phone. Logic is unit-tested against stand-ins. |
| Installer and code signing | Installer script written, **never built**. No signing. |
| GitHub Actions | Runs on each push. See the Actions tab for the result. |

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

Copyright (C) 2026 ammarhxp-max.

Air Mirror is free software under the [GNU General Public License, version 3](LICENSE), with no warranty. The receiver is built from UxPlay, which is why this licence applies. [docs/THIRD-PARTY.md](docs/THIRD-PARTY.md) lists the outside components.
