# iPhone → Windows 11 mirroring: approved blueprint (condensed)

Status: the wireless (AirPlay) app is built. This file keeps the original plan; the **Built so far** section below says where the build departs from it. For what works and what is untested, the README is the authority.

## Built so far (departures from the plan below)
- The app is **WPF + WebView2** on .NET 10, not WinUI 3: no Visual Studio or Windows SDK was available. The interface is HTML in `src/AirMirror.App/ui`, drawn from state the app sends it.
- Video is decoded **in-process by Windows' built-in H.264 Media Foundation transform** (through Vortice.MediaFoundation), not FFmpeg + D3D11VA. Output is converted from NV12 on the CPU and shown in a separate WPF window, like scrcpy's. No FFmpeg is shipped. Its speed on this laptop is unmeasured.
- The receiver is a **small program (`src/receiver`) linked against UxPlay's protocol library**, not `uxplay.exe`. It writes video and events to its stdout in a framed binary protocol, and stops when its stdin closes. No GStreamer is needed.
- There is **no sound** in this release; the receiver discards the audio.
- Windows changes go through a separate **elevated helper** with three fixed actions. The app itself never runs as administrator.
- Pairing uses the legacy PIN method (AirPlay feature bit 27), because the iPhone only asks for a PIN that way.
- The USB backend (stages 4 and 5) is not started.

## Facts about the target setup
- iPhone 11 (iPhone12,1), **iOS 27** (confirmed by the owner). Windows 11 Pro, Intel Core i7-1065G7 (Iris Plus), 15.6 GB RAM, Wi-Fi 6 on 5 GHz.
- Owner priority: **wireless first (AirPlay, phone unplugged)**.

## What is possible (summary)
| Path | Video | Control | Needs on iPhone | Status |
|---|---|---|---|---|
| AirPlay receiver (UxPlay) | Wi-Fi, view-only | None (protocol has no input channel) | Nothing | Stage 1 (first) |
| iOS 27 developer display stream + HID (pymobiledevice3) | USB (Wi-Fi unverified) | Touch, keys, buttons, clipboard | Developer Mode + disk image | Later stage |
| QuickTime USB protocol | n/a | n/a | n/a | Rejected: author abandoned Windows |
| WebDriverAgent | USB/Wi-Fi | Yes | Sideloaded agent | Not needed on iOS 27 |
| Bluetooth HID | None | Pointer/keyboard only | Nothing | Unverified, research only |

## Architecture
```
WinUI 3 app (C#/.NET)  ── IBackend ──┬─ AirPlay backend ── uxplay.exe (GPL-3.0, C/GStreamer)
 UI | Session mgr | Video | Input    └─ CoreDevice backend ── ios-bridge (Python, pymobiledevice3)
 video: FFmpeg + D3D11VA -> Direct3D 11 swap chain
 IPC: localhost only, random per-session token, no external listeners
```

## Stage order (reordered to wireless-first)
0. **Spike**: build UxPlay for Windows from a pinned commit; test discovery, firewall, latency on the real phone.
1. Foundation: repo, logging, session state machine, UxPlay supervisor.
2. Native viewer MVP: RTP ingest, FFmpeg D3D11VA decode, swap-chain render, fullscreen, resize.
3. Resilience: reconnect, diagnostics, settings, guided errors.
4. USB backend (iOS 27): mirroring + mouse/keyboard control.
5. Experimental: wireless control over the Wi-Fi developer tunnel (only if a spike shows it works).
6. Packaging: installer, winget manifest, docs.

## Known risks (honest list)
- AirPlay is view-only; control needs the USB (or experimental Wi-Fi tunnel) backend.
- AirPlay latency on Windows is unmeasured. Targets are goals, not results.
- Windows network profile "Public" restricts discovery; the firewall must allow the receiver.
- UxPlay 1.74 is labelled experimental upstream; build is from source (MSYS2). Pinned commit recorded in `sidecars/uxplay/build-uxplay.ps1`.
- DRM video is expected to be black over AirPlay (untested).
- After an AirPlay drop the iPhone probably must re-select this PC (to be tested).
- Licensing: UxPlay and pymobiledevice3 are GPL-3.0, so the project is proposed as GPL-3.0 (owner has not confirmed).

## Measured results
First real-device run, 25 December 2026 (iPhone 11, iOS 27):
- Video received: H.264, 500x1080 (portrait).
- PIN accepted to first picture: 0.47 to 0.57 s (three sessions).
- Session lengths: 60 s, 60 s and 78 s.
- Latency: not measured.
