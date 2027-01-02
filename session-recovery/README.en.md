# Restore LG TV Companion after switching Windows users

[中文](README.md) · [Streaming shortcuts](../README.en.md)

Try this optional helper if the TV stays on “No signal” after you switch users and select the other display with Win + P. It checks for `LGTVdaemon` in the current desktop session. If missing, it asks LG TV Companion’s existing scheduled task to start the listener in that session. By default, you control projection through Windows.

## Optional Error 50 workaround (experimental)

Only enable this if **Win + P → Second screen only** selects the LG TV and the default Sunshine log is available. Follow the checks below, then use this command instead of the normal install command. To upgrade an existing public installation, uninstall it first. This clears local bindings and logs.

```powershell
.\Setup.ps1 -Mode Install -RetryError50
```

After at least six seconds on the monitor alone, the helper looks for repeated Windows active display query errors (code 50) with both bound targets still available, followed by a return to the monitor within 35 seconds. It waits about six more seconds, then requests a wake through LG TV Companion. If webOS reports `Active` within about 30 seconds and Windows validates the external layout, it requests Second screen only once. A two-minute cooldown follows. Detected streaming, an inactive desktop, missing targets or additional displays cancel recovery. Debug logging is optional.

The error cannot identify the requested mode. False triggers and missed attempts are possible. Offline tests simulate decisions only. Actual wake depends on TV and network behavior. Check `status.log` for `Retry50` and subsequent output changes. Delete `retry50.flag` in the local installation directory below to disable retries while keeping session recovery.

## Expected behavior

| Active Windows output | No stream detected | Sunshine stream detected |
| --- | --- | --- |
| Monitor only | Put the TV in standby | Put the TV in standby |
| LG TV only | Try to wake the TV or restore the picture | Blank the panel if lit. Restore the picture on disconnect if the TV is still selected |
| Duplicate, extend or unknown | Skip extra power commands | Skip extra power commands |

Before requesting standby or blanking, the helper checks that the TV is on the PC’s HDMI input. It gives LG TV Companion time to act first, typically checking 4–17 seconds after a change. To use a phone or tablet as a trackpad, wait for blanking and then run `1-TV-Show.cmd` from the repository root. Switching desktop sessions or displays can trigger a new check.

## First-time setup

1. Use Windows x64, one monitor and one LG TV. You need 64-bit Windows PowerShell 5.1 or PowerShell 7 and the .NET Framework 4.x `csc.exe` compiler. The helper expects the default paths, configuration format and original scheduled task of [LG TV Companion 5.7.0](https://github.com/JPersson77/LGTVCompanion/tree/v5.7.0).
2. Pair a single TV (`Device1`). Enable automatic management and the HDMI input check before power-off. Select the PC’s HDMI port. Verify network wake and enable Always Ready if supported.
3. Keep the TV active. In LG TV Companion, enable **Support windows multi-monitor topology**, complete the Configuration guide and verify the TV mapping. Enable **Support remote streaming**, select **Display blanked** and apply the changes.
4. **Now use Win + P to activate only the non-TV monitor** and keep the desktop unlocked. The installer binds the sole active display as the monitor and reads the TV identity from the topology configuration. Verify the actual picture since display numbers vary.

Open a standard PowerShell window in this directory. Run the check first. It builds a temporary executable, runs offline tests and checks local settings and the task definition without registering a task or controlling the TV. For the build and offline tests alone, use `-Mode Test`.

```powershell
.\Setup.ps1 -Mode Check
```

After the check succeeds, install the helper. Repeat step 4, the check and the installation **in each Windows account that needs recovery**. Avoid running two versions of the helper together.

```powershell
.\Setup.ps1 -Mode Install
```

Installation starts the background worker immediately. The per-user task uses the interactive token without storing a password. It triggers at logon, console or remote session connection and unlock. Only the active local console desktop performs recovery. Local policies may restrict access to the original task or prevent task registration.

## Verification and limits

- Select each single display in turn. Switch users and repeat. Then select only the TV, connect through Moonlight, switch users and disconnect. Check for blanking and restoration. If you select only the monitor before disconnecting, the TV should stay in standby.
- Detection relies on recent connect and disconnect records in `%ProgramFiles%\Sunshine\config\sunshine.log`. A missing, rotated or stale log or concurrent clients can cause incorrect detection. The TV may light up unexpectedly. Do not rely on blanking for privacy. RDP and virtual displays are outside the intended setup.
- If changing ports or displays changes the device paths, redo the topology mapping and then uninstall and reinstall the helper. Wake depends on the TV having power and network access.

## Local data and removal

The helper reads LG TV Companion settings and logs and the Sunshine log locally. It calls LG TV Companion to control the TV and does not upload these files. Under `%LOCALAPPDATA%\LGTV-Streaming-Shortcuts\SessionRecovery`, `displays.txt` contains display paths and `status.log` contains timestamps and state changes. Keep these files, pairing data, original logs and exported tasks private.

Run the following in each account where you installed the helper. It removes that account’s task, worker, display binding and status log. LG TV Companion and its settings remain in place.

```powershell
.\Setup.ps1 -Mode Uninstall
```
