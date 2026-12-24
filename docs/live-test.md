# December 24, 2026 · Controller, receiver and Steam Input

I used Ultimate 2 Lab 0.4.0-beta.1 on one Ultimate 2 Wireless for PC and its included receiver. This run used all three changes together. The 0.4.0 release adds the checklist, updates the prompts and includes this test record. The firmware transactions and Steam file replacement code are unchanged. I ran the release build through the offline tests without flashing the hardware a second time.

## Installation record

- [x] Checked the Steam client and the original signed SDL3.dll. Saved a second copy of the original.
- [x] Unplugged the receiver. Connected the controller by USB, selected Controller, confirmed the cable setup and ran Check and back up. Two 128 KiB reads matched stock 1.10.
- [x] Ran Test restart. The same stock hash matched in normal mode, in update mode and back in normal mode. No sectors were erased.
- [x] Reviewed the controller change, typed the device confirmation and clicked Install patch. Lab checked the original again before writing. Both sectors passed readback. The entire lower 128 KiB matched the expected patch before and after restart.
- [x] Ran Check and back up again. Compared both files independently. Exactly 27 bytes differed, all in sectors 0x10000 and 0x1C000.
- [x] Disconnected the controller, turned it off and connected only the receiver. Selected Receiver. Both backup reads matched stock 1.06.
- [x] Repeated Test restart on the receiver. The three stock comparisons passed. Closed Steam after its last app exited.
- [x] Reviewed and installed the receiver patch. Lab verified both sectors and the lower 128 KiB before and after restart. Ran Check and back up again. Exactly 43 bytes differed in sectors 0x0B000 and 0x0E000.
- [x] Checked that Steam was closed. In Lab, reviewed and installed the reader patch. Verified both saved originals against the initial file. The installed DLL differed in the expected 296 bytes. Its original signature no longer validates.
- [x] Reopened Steam. Checked that steam.exe loaded the expected DLL path and that the modified hash was still on disk.
- [x] Pressed Home alone from fully off in 2.4G mode. Windows reported 2DC8:6012. Steam selected slot 0. A short probe received 3,007 valid fine reports. B + Home was tested in the [earlier round trip](round-trip.md).
- [x] Closed Lab. Ran the [separate Steam output tester and HID recorder](../measurement/README.md) for 60 seconds. No bridge was running and no XInput slot was visible outside Steam.

I left all three changes installed. The [previous firmware restore test](round-trip.md) used the same pair. Both Steam restore paths were tested on disposable copies. No interrupted write was attempted on real hardware.

## What reached Steam

Steam client build 1797911173, SDL3.dll file version 11.36.18.21. The [Steam guide](steam-input.md) lists the exact original and modified hashes. The diagnostic ran in the foreground throughout.

| Axis | Standard field | Fine field | XInput seen by the Steam-launched tester |
| --- | ---: | ---: | ---: |
| LX | 255 | 10,588 | 6,664 |
| LY | 256 | 10,309 | 6,540 |
| RX | 255 | 10,435 | 6,685 |
| RY | 256 | 11,058 | 7,050 |

Each row counts distinct values during the same movement. Both HID columns came from the same packets. The standard fields are still present. Counts depend on motion and sampling. They do not establish sensor bit depth or precision.

Windows received 59,967 reports at 1,000.03 reports/s with a median gap of 0.9997 ms. There were zero disconnects and zero inconsistencies between the standard and fine fields. During circles, the recorder saw about 804 changed stick states/s at the receiver and 449/s at the tester. These are movement-dependent counts, not an input latency measurement or a guaranteed polling rate.

Both triggers reached 255. PL, PR, L4 and R4 each matched a different test binding. A and B also matched. The test used a Steam-launched diagnostic. Individual games can have different bindings or read the controller directly. Lab's Record 40 s checks the controller side only.

## How long it took

On this PC, Test restart took about 24 seconds for the controller and 70 seconds for the receiver. Install and verification took another 38 and 97 seconds respectively, excluding the two backup operations. Wait for the result on screen. Never use these times as a reason to disconnect USB.

[Setup checklist](checklist.md) · [Firmware restore and failure handling](install-restore.md)
