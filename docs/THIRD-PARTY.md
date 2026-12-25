# Third-party components

Air Mirror is released under the GNU General Public License, version 3 (see [LICENSE](../LICENSE)). Each licence below was checked against the component's own licence file, source headers or package metadata on 25 December 2026.

| Component | Used for | Licence |
|---|---|---|
| [UxPlay](https://github.com/FDH2/UxPlay) `lib/`, commit `0555e0e3a8e910443940a5be53c42fcaa813341c` | AirPlay protocol library inside the receiver program | LGPL-2.1-or-later, except the parts below |
| UxPlay `lib/playfair` | Part of the AirPlay handshake | GPL-3.0 |
| llhttp (inside UxPlay `lib/`) | Reading HTTP requests | MIT |
| OpenSSL (libcrypto) | Cryptography in the receiver | Apache-2.0 |
| libplist | Apple property lists in the receiver | LGPL-2.1-or-later |
| MinGW-w64 runtime (winpthreads) | Receiver runtime DLL | MIT and BSD-3-Clause |
| .NET runtime | Included in the published build | MIT |
| Vortice.MediaFoundation | Calls Windows' H.264 decoder | MIT |
| Microsoft.Web.WebView2 | Draws the window | Microsoft's licence, included in the package |
| xunit | Tests only | Apache-2.0 |

Source for the receiver: `src/receiver/` holds the program, and `sidecars/uxplay/build-uxplay.ps1` fetches the exact pinned UxPlay commit it links. The receiver also follows parts of UxPlay's own `uxplay.cpp` (GPL-3.0).

The app does not use Apple's Bonjour SDK; UxPlay's own mDNS responder is used.
