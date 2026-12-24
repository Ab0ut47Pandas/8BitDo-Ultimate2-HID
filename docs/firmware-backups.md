# Firmware backups in Ultimate 2 Lab 0.2.0

This page covers 0.2.0 and its backup format. For the firmware writer in 0.3.0, see [install and restore](install-restore.md).

In 0.2.0, **Firmware** identifies the tested stock and modified programs on the 8BitDo Ultimate 2 Wireless Controller for PC and its included receiver. It can read, save and verify local firmware backups. There are no commands to flash, restore, restart or enter the bootloader.

![Controller connection and backup controls](firmware.png)

## Make a backup

Close 8BitDo's updater and configuration software. Open **Firmware** between input recordings. This ends the live input session or replay. The cards show the newest saved file for each component on this PC. Run a new check to identify the connected device.

| Select | Setup | Tested firmware | Known modification |
| --- | --- | --- | --- |
| Controller | Remove the receiver. Connect only the handheld by USB in normal XInput mode. | 1.10 | Home starts HID, B + Home starts XInput |
| Receiver | Unplug the controller cable and turn the handheld fully off. Leave only the included receiver connected. | 1.06 | Additional fine stick fields in native HID |

1. Confirm the connection in the checkbox. Windows reports the same XInput ID for a wired handheld and an active wireless receiver. The USB interface alone cannot establish which cable you used.
2. Choose **Check and back up**. The app checks the firmware and automatically saves a new file when both reads match. Keep the connection unchanged until the result appears. **Cancel read** stops between transfers.
3. Use **Open backups** to find the file in `%LOCALAPPDATA%\Ultimate 2 Lab\Backups`. Keep a private copy on separate storage. Choose **Verify backup file** to check a copy without connecting hardware.
4. Repeat for the other component. There is no need to reconnect the first device.

A stock backup contains stock bytes. A modified backup preserves the modified bytes. Keep the original stock file even if you make later backups. Each new file has a unique name. **Never share a backup as an input test result or use one from a different device.** Files may contain device-specific data. They stay separate from the results ZIPs under Documents.

## What verification covers

The app checks the USB attributes, product name, HID usage and report lengths. It rejects bootloader mode, mixed device IDs and ambiguous targets. A normal-mode version request precedes the header read. Unsupported versions and unexpected headers stop the check. Supported versions alone cannot identify a patch.

The app reads bytes `0x00000–0x1FFFF` twice through the same handle. It checks the boot region and the installed program against the tested SHA-256 hashes, compares both reads, and repeats the interface and version checks. A different boot region or program is treated as unsupported even if the displayed version matches. Hardware coverage is one pair. A recognized program does not establish that flashing is safe.

The resulting 128 KiB covers the boot region, the program and both complete sectors involved in the corresponding experiment. It excludes upper storage. It is neither a whole-chip image nor a guaranteed copy of pairing, calibration or profile data.

A `.u2backup` is a ZIP container with `lower.bin` and `manifest.txt`. The manifest records the component, UTC creation time, reported version, stock or modified classification, byte range, read count and two SHA-256 hashes. The app reopens the temporary file, validates the manifest and image and compares the digest with the in-memory read before renaming it. Verification checks consistency and known firmware content. It cannot authenticate the owner, establish a unique hardware identity or prove the file can recover a failed device. Do not rename it to `.dat` or submit it to an updater.

## If a check stops

- **Waiting for USB** — Disconnect any other 8BitDo devices and check the selected connection. The app rescans automatically. An active receiver in HID mode cannot be backed up until the controller turns off.
- **Unsupported version or unknown program** — Keep the device as it is. A new build needs separate review.
- **Timeout, short read or mismatch** — Close other tools using the controller, check the cable and retry. No completed backup is created for a failed read.
- **Unverified file** — Preserve any other copies. Verify each separately. If the device still works, make another backup.

The stock device reads on one controller and receiver matched earlier stock readbacks across all 131,072 bytes each. Saved modified images were checked offline. Recovery after an interrupted hardware write remains untested.
