# LGTV Streaming Shortcuts

English · [简体中文](README.md)

Switch between watching a Moonlight stream on your tablet and using your tablet as a trackpad while watching the TV. These Windows commands control the panel through [LG TV Companion](https://github.com/JPersson77/LGTVCompanion) without ending your stream.

## Quick start

1. Install LG TV Companion on Windows, pair the TV and verify that the app can control it. Make sure the intended TV is the first entry in the app's device list (`Device1`).
2. [Download the ZIP](https://github.com/Jazzwind/LGTV-Streaming-Shortcuts/archive/refs/heads/main.zip) and extract it on the Windows host.
3. Start a desktop stream. Once the tablet shows a stable picture and the TV is showing this PC, double-click a file from the streamed desktop.

| File | Action |
| --- | --- |
| **1-TV-Show.cmd** | Restore the TV picture. This can also wake a TV in standby. |
| **2-TV-Blank.cmd** | Blank the panel while leaving the TV running. The TV may also mute. |

**Manual blanking bypasses the automatic HDMI input check.** Make sure nobody is using the TV for something else. Blanking the panel does not tell Windows to move the desktop to a different monitor. Wait until you can control the PC from your tablet before blanking.

The commands use `LGTV Companion.exe` in its default installation directory with `-screenon Device1` and `-screenoff Device1`. They do not wait for the TV to respond. `Device1` refers to the app's device list, independent of Windows display numbers. For other devices or custom install locations, use the generator below.

## Optional local shortcuts

Open PowerShell in the extracted folder. The generator creates two shortcuts in `Shortcuts` without sending TV commands or overwriting existing shortcuts.

```powershell
.\Create-Shortcuts.ps1 -Language en
```

For a second paired TV, a custom path or a separate output folder, adjust this example.

```powershell
.\Create-Shortcuts.ps1 -DeviceNumber 2 -Language en -AppPath 'D:\Apps\LGTV Companion\LGTV Companion.exe' -OutputDirectory '.\TV2'
```

The generator supports Windows PowerShell 5.1 and PowerShell 7. You can use the two `.cmd` files without running PowerShell. If Windows blocks a downloaded script, review its contents and follow your local execution policy.

Windows shortcuts may include the originating computer name and volume identifiers. Share the source files and generate `.lnk` files locally. Keep pairing data and logs private.

## Using the controls

- **Automatic blanking** — In LG TV Companion settings, enable Support remote streaming and select Display blanked. Detection can take a few seconds. To use both screens, wait for automatic blanking, then run `1-TV-Show.cmd`. The TV may light up again when the stream ends.
- **Trackpad** — On iPad, select Touch Mode → Touchpad in Moonlight. For host audio, check Play Audio on PC and the Windows audio output device.
- **Monitor switching** — Use Win + P to change the Windows output. For supported TVs, enable Always Ready and use Support windows multi-monitor topology → Configuration guide in LG TV Companion. Keep the TV active during setup. A remote session can temporarily suppress topology changes.
- **Recovery** — If the TV is awake but shows no desktop, check the HDMI input and Windows projection mode. After a mains power interruption, you may need to turn on the TV with its remote so it can reconnect to the network.

## Optional multi-user session recovery

If the TV stays on a “No signal” screen after switching Windows users, see [Session Recovery](session-recovery/README.en.md). It asks LG TV Companion to start its listener if missing from the active desktop and checks TV power against the current display and stream state.

The basic shortcuts install no background software. Remove them by deleting the extracted folder and the shortcuts you generated. The optional recovery tool has a separate installer, per-user scheduled task and background process. Its [guide](session-recovery/README.en.md) includes removal instructions.

[Official commands](https://github.com/JPersson77/LGTVCompanion/blob/v5.7.0/Docs/Commandline.md#power-commands-lgtv-companion-and-lgtvcli) · [Manual and automatic control logic](https://github.com/JPersson77/LGTVCompanion/blob/v5.7.0/LGTV%20Companion%20Service/companion.cpp#L477-L612) · [Moonlight touchscreen controls](https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide#touchscreen-controls)
