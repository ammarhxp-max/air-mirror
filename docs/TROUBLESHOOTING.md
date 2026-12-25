# Troubleshooting

Press **Save diagnostics…** (in the Network changes panel, or on an error screen) to save a text report. It holds versions, the results of the checks and the recent log. It does not hold the PIN, the iPhone's name, your network's name or any address.

## The iPhone doesn't list "Air Mirror"

1. Air Mirror must be on **Waiting for your iPhone** (not an error screen).
2. The PC and the iPhone must be on the **same Wi-Fi network**. Guest networks, and some routers, isolate devices from each other. VPNs on either side get in the way too.
3. The network must be **Private** on the PC. Windows blocks incoming connections on Public networks. Windows sometimes switches a network back to Public after a restart; Air Mirror checks every time you press Start.
4. The firewall rule must exist (the Setup step, or the error screen offers **Add rule…**).
5. Another receiver such as UxPlay holding the same ports will stop Air Mirror from starting. The error screen names the ports.
6. Turn the iPhone's Wi-Fi off and on, then open Screen Mirroring again.

## "The firewall isn't set up" even though I added the rule

A Windows **Block** rule beats an Allow rule. Windows creates Block rules itself when a firewall prompt is dismissed instead of allowed. Air Mirror says so when it finds one, and it never removes rules it didn't create. Open Windows Security, then Firewall & network protection, then Advanced settings, then Inbound Rules, and remove the Block rule for `airmirror-receiver.exe`.

The rule names a **specific file path**. If you moved the app folder, press **Add rule…** again; it replaces the old one.

## The PIN doesn't match

Type the PIN shown in Air Mirror at that moment. It is random for each pairing. After a wrong PIN, Air Mirror returns to waiting and the iPhone has to be pointed at "Air Mirror" again.

## "Air Mirror couldn't read your iPhone's video"

Pairing worked but no picture could be decoded within 12 seconds. Possible causes:

- Windows is an "N" edition without the Media Feature Pack, so it has no H.264 decoder. The Setup checks show this.
- Your iOS version sends something this release doesn't handle. Save diagnostics and keep them with a note of the iOS version.

## There is no sound

Expected. This release discards the audio.

## I can't tap or type on the PC to control the iPhone

Expected. AirPlay is view only.

## The picture stopped after the PC slept or the Wi-Fi changed

Air Mirror restarts its receiver when the PC wakes or the network changes, and shows **Connection lost** while it recovers. Re-select "Air Mirror" on the iPhone if it doesn't reconnect by itself.

Right after waking, Windows lists the network as **Public** until it has recognised it. Air Mirror waits up to 30 seconds (**Getting ready**) before believing that. If it still says Public, the network really is set to Public, or Windows needed longer: press **Stop**, then **Start**.

## Undo everything Air Mirror changed

In the app: **Network changes**, then the undo button next to each item. Each undo asks for administrator approval.

By hand, in an administrator PowerShell:

```powershell
Remove-NetFirewallRule -DisplayName "Air Mirror receiver"
Get-NetConnectionProfile                                   # find the InterfaceIndex of your network
Set-NetConnectionProfile -InterfaceIndex <number> -NetworkCategory Public
```

The installer script (not built yet) is written to remove the firewall rule on uninstall. It never changes your network type back; do that first, from the app.

## Where things are stored

`%LOCALAPPDATA%\Air Mirror\` holds `settings.json` (setup done, and the undo list), `logs\air-mirror.log` and `WebView2\` (the window's cache). Delete the folder to reset the app; that doesn't undo Windows changes, so use **Network changes** first.

## Security notes

- The helper that edits the firewall runs with administrator rights and is only started on request. If Air Mirror lives in a folder that other programs running as you can write to (such as the folder this repository builds into), a program running as you could replace that helper. The installer puts everything under Program Files for this reason. Treat a build run from your own folders as a development setup.
- The release is not code-signed yet, so Windows shows "Unknown publisher" on the approval prompt.
