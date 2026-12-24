# Steam Input · Ultimate 2 Lab 0.4.0

Open **Steam** on the dashboard to check your installed client. You can do this with Steam running. Launching the app, reading a controller or opening the Steam screen will leave the Steam files unchanged.

**Only the modified 2.4 GHz receiver in wireless HID mode supplies the extra stick data.** The four extra buttons already work in stock wireless HID. If all you want is the buttons or the startup swap, skip the Steam patch. The reader affects Steam’s local copy of SDL. A game that reads the physical device itself can still use the standard 8-bit values.

**Experimental.** Modifying `SDL3.dll` invalidates Valve’s signature on that file. Steam may reject or replace it. I verified the December reader in a [60-second Steam-launched diagnostic](live-test.md). Restore was tested on disposable copies. See the [Steam checklist](checklist.md#steam) before installing.

## Check compatibility

The first card shows the Windows version of `steam.exe` and, when available, the build number from its matching Steam package manifest. The second shows the file version of `SDL3.dll`. The exact SHA-256 of the reader determines whether a change is available. The two supported files both report SDL 3.5.0 internally.

If automatic detection misses your installation, use **Choose folder** to select the actual local Steam client directory with both files. **Check again** refreshes the status. A game directory or Steam library is the wrong location. Network locations, links and junctions are unsupported.

![Steam reader status preview with a supported original](screenshots/07-steam-reader.png)

## Install or restore

1. Save and close games and apps using Steam. Check the system tray for apps that keep running after you close their windows. Exit Steam fully. Click **Check again** and look for **Closed**. Keep Steam closed until Lab verifies the change.
2. On a supported stock file, select **Review patch**. On a recognized modified file, select **Review restore**.
3. Check the selected path, client and action. Tick the acknowledgement to enable **Install reader patch** or **Restore stock reader**. Cancel returns without changing any files.
4. Wait for the verification result. After a successful change, reopen Steam and click **Check again**. Expect **Running** and **Modified · Fine HID reader** after installing, or **Stock · Supported** after restoring. A client update can replace the file. Lab never reapplies a change automatically.

![Preview of the install confirmation](screenshots/12-steam-install.png)
![Preview of the confirmation before restoring the reader](screenshots/08-steam-restore.png)

Before installation Lab saves a verified copy of the original under `%LOCALAPPDATA%\Ultimate 2 Lab\Steam backups`. Keep these files private. The app prepares a replacement in the Steam folder, checks its hash, checks the existing file again, then uses Windows file replacement and verifies the result. Restore reverses the known differences and checks the exact stock hash. It also works if the original backup is missing. This applies only to Steam. Firmware restoration still requires the original device backup.

- **Unsupported build** means that neither known original nor either known modification matches. Both actions stay disabled. Never copy an older DLL over an unknown update.
- **Access denied or file in use** means you should check the selected directory, Steam processes and Windows permissions. The app does not close Steam, elevate itself or relax permissions.
- **Backup verification error** means a previous backup failed its hash check. Preserve the suspect file separately. The app will refuse to overwrite it.
- **Replacement verification failed** means you should keep Steam closed and preserve the file paths and message shown. A new or unknown reader cannot be restored by this tool.

## Tested Windows x64 readers

| DLL file version | SDL revision | Bytes | Validation |
| --- | --- | ---: | --- |
| 11.15.70.27 | ab5541ec5 | 3,093,144 | Original Steam Input experiment and offline replay |
| 11.36.18.21 | c53ff74f2 | 3,099,800 | Offline replay and live Steam Input diagnostic |

| Reader | SHA-256 |
| --- | --- |
| October stock | `e8656a70d57eb5cfa5e20a4c96c45f7f72325a3a109135e919d033f233fa3fb7` |
| October modified | `55a6d7993ad945fa26ee30b046d553e3c1d7c7b8f97c064e491158af1aad30df` |
| December stock | `547c92083d65045f7df0415b3ba17e59df9b5a4b550cfc8410b4d1606da7e414` |
| December modified | `481a4b2e7a77291b35128f4a767629f2482bd231c2879be7454a67315c8a5d6c` |

The app carries only the differences for each reader. Both reconstructed files matched their offline test copies byte for byte. Installation and restoration passed on temporary copies, including missing-backup restoration. Tests also covered a damaged backup, a running client, a locked DLL, a changed client, a same-version unrecognized file and changes during replacement. I then installed the December change on the live client using the beta, reopened Steam and checked that the modified DLL stayed in place.

Across three saved HID recordings with 145,222 reports, both modified readers retained all 8,965 changes where the original four stick bytes stayed constant. All four readers agreed on the separate 119,982-report stock recording. These are parser results. They do not establish input latency, game behavior or any increase in report rate.

The [October tools](steam-reader.md) still apply to the first reader only. The Windows app has separate support for both files. The screenshots above use test data.
