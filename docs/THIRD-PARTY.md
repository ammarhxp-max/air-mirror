# Third-party components

Licences below are listed from memory of each project's published licence. **Confirm each one against its source before any public release.**

| Component | Used for | Licence (to confirm) |
|---|---|---|
| [UxPlay](https://github.com/FDH2/UxPlay) `lib/`, commit `0555e0e3a8e910443940a5be53c42fcaa813341c` | AirPlay protocol library inside the receiver program | GPL-3.0 (the `lib/playfair` part is GPL-3.0) |
| OpenSSL (libcrypto) | Cryptography in the receiver | Apache-2.0 |
| libplist | Apple property lists in the receiver | LGPL-2.1 |
| MinGW-w64 runtime (winpthreads) | Receiver runtime DLL | permissive |
| Vortice.MediaFoundation | Calls Windows' H.264 decoder | MIT |
| Microsoft.Web.WebView2 | Draws the window | Microsoft's own licence |
| xunit | Tests only | Apache-2.0 |

Because the receiver is built from GPL-3.0 code, anyone who receives it must be able to get the corresponding source. `sidecars/uxplay/build-uxplay.ps1` fetches the exact pinned commit, and `src/receiver/` holds the program that links it.

The app does not use Apple's Bonjour SDK; UxPlay's own mDNS responder is used.
