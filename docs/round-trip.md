# Install, test and restore on one Ultimate 2 Wireless for PC

On December 23, 2026, I used the Firmware screen in Ultimate 2 Lab 0.3.0-private.1 to test the receiver and controller separately. Each time, I changed one device while the other stayed stock. Steam stayed as it was. Both devices finished on stock firmware.

| Component | Version | Differences after install | Differences after restore |
| --- | --- | --- | --- |
| 2.4 GHz receiver | 1.06 | 43 bytes across two sectors | 0 of 131,072 bytes |
| Controller | 1.10 | 27 bytes across two sectors | 0 of 131,072 bytes |

Each operation started with two matching reads and a USB restart test. The app verified each programmed sector and compared all 128 KiB in update mode and again following restart. The final backups matched the original reads. Upper settings were outside the comparison. The version strings stayed the same.

**Both devices could still boot when I restored them.** I did not interrupt a physical write. The [offline tests](validation.md) cover simulated failures and the public rebuild. See [install and restore](install-restore.md) for the prerequisites.

## Receiver 1.06

The controller ran stock 1.10. I recorded wireless HID after installing the receiver change and before restoring the receiver. All 40,001 reports contained valid fine fields alongside the standard axes. Each row compares two representations of the same physical movement.

| Stick axis | Distinct standard values | Distinct fine values |
| --- | ---: | ---: |
| Left X | 255 | 8,181 |
| Left Y | 256 | 8,495 |
| Right X | 255 | 9,252 |
| Right Y | 256 | 9,018 |

Of the 40,000 successive pairs of reports, 11,984 showed a stick change in both formats. Another 2,572 changed only in the fine fields. The other 25,444 stayed the same in both. That gives 14,556 changes in total for the fine fields. Multiple axes changing together count once.

Both triggers reached 255. PL, PR, L4 and R4 each registered once. Windows delivered 1,000.026 reports/s. The median read interval was 1.000 ms, the 99th percentile was 1.091 ms and the largest gap was 6.032 ms. Host scheduling and buffering affect these intervals. This test measures output values and arrival times. Sensor accuracy, physical latency and game output require separate measurements.

![End of the 40-second wireless HID replay showing accumulated axis values and extra button presses](screenshots/02-receiver-replay.png)

The counters across the top show the last second, when I had released the sticks. The code and button counts cover the entire run. The 60-second comparison in **Stock vs. patched** comes from a different recording.

### Reproduce the counts

In the ZIP, open **Replay a capture** and select `replays/receiver-hid.csv.gz`. The source tree stores the same file under `evidence/round-trip/`. The public replay uses relative timestamps in 100 ns units derived from the original microseconds. The stick fields, triggers, low hat nibble and four extra buttons are retained. The remaining buttons, motion, battery and unused fields are zeroed. Ignore the sensor counter for this file. The build runs the decoder against all 40,001 reports.

The original recording was saved before restoring the receiver. After restore I verified the firmware contents and the normal idle USB interface. I did not repeat the full movement sequence with the restored receiver.

## Controller 1.10

USB was connected directly for installation and restoration. The startup tests used the stock receiver with the controller cable disconnected and the rear switch on 2.4G. I started from fully off each time.

| Button | Modified controller | After restore |
| --- | --- | --- |
| Home | Wireless HID, `2DC8:6012` | XInput, `2DC8:310B` |
| B + Home | XInput, `2DC8:310B` | Wireless HID, `2DC8:6012` |

Windows saw XInput on slot 0 and one additional XInput connection before the final HID connection. Both HID checks showed standard 8-bit fields from the stock receiver. The startup change worked on its own.

## Verification hashes

SHA-256 covers the first 131,072 bytes for each device. The public build checks these same values.

| Device | Image | SHA-256 |
| --- | --- | --- |
| Receiver | Original and restored | `d54dd177017aa94d19c7adf2ad927f2c6cd9ea24c1085d504a051582459ac624` |
| Receiver | Modified | `9815ce7d60c6f8cafb3ed910da3c170df3def11a12758222681dd82a36ee7404` |
| Controller | Original and restored | `46c40755caf8ee2d3da734ee378cf7a9322ef51ee3c35cd9af0a8d5f54d0e4af` |
| Controller | Modified | `368cb3a54993761ddbadf1640950bc3b821d34596893ef421fda946f1f1f22bf` |

The physical test executable had SHA-256 `e53d006605f12dda022dc2c0b70f62abd892460b714dff49edc76041a35139dd`. Use the separate published ZIP checksum to verify the public download.
