# Ultimate 2 Lab · Firmware installation and restoration

Ultimate 2 Lab 0.4.0 · Windows x64 · .NET Framework 4.8

[Open the setup checklist](checklist.md) or choose **Checklist** inside Lab. The app opens the page for the part you selected. Close the checklist to use the controls. The boxes only track your progress.

**A failed write can brick the device.** Only one controller and receiver pair has been tested. Restore requires a working USB connection in normal mode and your original backup. Recovery after an interrupted write is untested.

For input measurements, stay on the dashboard. The [0.2.0 release](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.2.0) also supports measurements and backups with no firmware writer.

## What changes

| Component | Original firmware | Install | Restore |
| --- | --- | --- | --- |
| Ultimate 2 Wireless for PC | 1.10 | Home starts wireless HID. B + Home starts XInput. | Home starts XInput. B + Home starts wireless HID. |
| Included 2.4 GHz receiver | 1.06 | Adds four fine stick fields while retaining the standard HID axes. | Returns to the original HID report contents. |

The changes are independent. These firmware operations leave Steam unchanged. [Steam Input](steam-input.md) has its own review and restore controls in 0.4.0. Standard readers still see 8-bit axes. A compatible reader must use the extra receiver data. The receiver change does not raise the USB report rate. An earlier intermittent wireless stall remains unexplained.

## Before using Firmware

Close 8BitDo's configuration utility and updater. Use stable power and a direct USB port. Disconnect other 8BitDo devices. Keep the PC awake and do not start another utility, restart Windows or disturb USB during the test.

- For **Controller**, unplug the receiver. Connect the handheld by cable without holding any buttons. Windows can show the same XInput ID for a wireless connection, so check the cable yourself.
- For **Receiver**, turn the handheld off, unplug its cable and plug in the receiver alone.

![Controller setup on the Firmware screen](screenshots/10-firmware.png)

## Check, install or restore

1. Select the connected component. The two cards show saved backups. Confirm the connection and choose **Check and back up**. Two reads must match. Keep a private copy of the stock file on separate storage.
2. Choose **Test restart**. The app enters update mode, reads the device, returns to normal mode and verifies the result. This step sends no erase or program commands. Stop here to leave the firmware unchanged.
3. A stock image enables **Review install**. An exact match to the tested modification enables **Review restore** if the original stock backup is still in the backup folder. A file you open through **Verify file** cannot authorize a change.
4. Review the component, action and stock backup. Cancel to exit without writing. Type the displayed phrase exactly. **Install patch** or **Restore stock** starts the write. No flash sectors change before that click. Keep the connection unchanged until the result appears. There is no cancel during programming.
5. On success the app has checked each sector and compared all 131,072 bytes before and after restart. Tick the setup box again and choose **Check and back up** to save the new state. Expect **Modified · startup** for the controller or **Modified · fine HID** for the receiver. After a restore, expect **Stock**. Stop there. A new backup makes the reverse operation available for a future session. You do not need to run another restart test now.

Backups are in `%LOCALAPPDATA%\Ultimate 2 Lab\Backups`. Logs are in `%LOCALAPPDATA%\Ultimate 2 Lab\Maintenance`. Keep both private. The app never includes them in the input recording ZIP.

After you save the new backup, you can unplug that part. Switching cables can make the old selection say **Connection lost**. If the write and the second backup already finished, select the other part and confirm its setup. If the connection drops during a write, follow the failure instructions below.

## Review screens

The app generated these previews with simulated devices and test backups. Check the device name and action before confirming. Keep your original stock backup even after restoring.

![The restart test checks three reads without erasing any sectors](screenshots/11-restart-test.png)
![Install review for receiver 1.06](screenshots/03-receiver-install.png)
![Install review for controller 1.10](screenshots/04-controller-startup.png)
![Restore review for receiver 1.06](screenshots/05-receiver-restore.png)
![Restore review for controller 1.10](screenshots/06-controller-restore.png)

## Limits and failures

The controller patch changes 27 bytes in the sectors starting at 0x10000 and 0x1C000. The receiver patch changes 43 bytes in the sectors starting at 0x0B000 and 0x0E000. Each action rewrites two complete 4 KiB sectors. The boot area and upper settings are outside the write plan. The backup covers only the lower 128 KiB. The version numbers stay the same.

The app checks the entire lower image against the lab pair, including the data surrounding the program. A matching version number alone is insufficient. No alternate image or arbitrary file can be selected for writing. The backup identifies image contents, not a unique hardware serial number.

**A failed or interrupted write can leave the device unusable.** Restore requires a normally booting device, the known modified image and a matching original backup. Hardware recovery after an interrupted erase has not been proven.

If a write stops, keep USB connected. Do not power cycle, retry or remove a pending marker. Save the message and check the local maintenance log. A pending marker blocks further changes for that component until the failure is investigated. The app will not start an incomplete program on purpose or automatically retry a flash operation.
