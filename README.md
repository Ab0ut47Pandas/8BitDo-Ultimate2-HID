# Ultimate 2 Lab 0.4.0-beta.1

Windows x64 tester for the **8BitDo Ultimate 2 Wireless Controller for PC** and its included 2.4 GHz receiver.

> [!WARNING]
> **The optional Steam patch is experimental.** I tested installation and restore on copies of both supported files. The December reader (`11.36.18.21`) passed offline replay, but I haven’t tested it in a live game through Steam Input. Patching `SDL3.dll` invalidates Valve’s signature on that file. Steam may reject it or replace it during an update.
>
> **If you only want independent paddles, skip the patch.** Stock wireless HID already exposes PL, PR, L4 and R4. The extra stick detail requires a modified receiver and a compatible reader.

[Download 0.4.0-beta.1 for Windows x64](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.4.0-beta.1) · [0.3.0 without the Steam patch](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.3.0) · [Read-only 0.2.0](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.2.0) · [Build from source](lab/README.md) · [Hardware results](docs/round-trip.md)

**You can try the comparison without a controller.** Extract the ZIP, open `Ultimate2Lab.exe` and select **Stock vs. patched**. Use **Replay a capture** to open `replays/receiver-hid.csv.gz` or **Record 40 s** to measure your own controller. These features leave firmware and Steam alone.

> **Firmware writes can brick the controller or receiver.** I tested one pair. The app requires the exact 128 KiB images from that pair, so even a device with the same version can be refused. Restore worked on both devices while they still booted. Recovery after losing power or USB during a write is untested. Read the [install and restore guide](docs/install-restore.md) first.

## What changed

| Device | Stock | Optional change |
| --- | --- | --- |
| Receiver 1.06 | Four 8-bit stick axes in wireless HID | Keeps those axes and adds four 16-bit fields with the finer values the receiver already has. |
| Controller 1.10 | Home starts XInput. B + Home starts wireless HID. | Home starts wireless HID. B + Home starts XInput. |

The two changes work independently. PL, PR, L4 and R4 already register separately in stock wireless HID. The controller change affects startup only.

## Steam Input in 0.4.0-beta.1

Choose **Steam** on the dashboard to check the client build, DLL version and reader status. This check is read-only. The app enables changes only for exact matches of two tested Windows x64 readers. Unknown files stay untouched.

Read the [Steam installation and restore guide](docs/steam-input.md) before changing anything. Exit Steam and all games first. A recognized patch can be reverted from the same screen.

## Stick data

![Left stick Y over the same 100 reports, with 5 standard values and 74 fine values](docs/screenshots/01-stick-comparison.png)

Both graphs use the same 99 ms of movement. The bars below them cover the full minute. The receiver still delivered about 1,000 reports/s. Distinct values depend on movement and recording length. They tell us how much detail reached the PC, without measuring sensor accuracy or latency.

During a separate [40-second receiver test](docs/round-trip.md), the finer fields changed 2,572 times while all four standard axes stayed put. The app then restored the receiver to stock. I repeated the install, startup checks and restore on the controller. Both final backups matched their originals byte for byte across the lower 128 KiB.

An earlier [wireless stall](docs/wireless-stall.md) remains unexplained. Windows kept receiving reports while the stick values barely changed. The dashboard shows report arrivals and stick changes separately for that reason.

## Result

The stock receiver reduces four 16-bit source stick values to four 8-bit values when building its native HID report. The finer values reach the receiver in this mode; they are discarded during report construction.

A receiver patch copies those source words into eight previously zero vendor bytes. It preserves the existing axes, buttons, triggers, descriptor, report length and device identity. A matching patch to Steam's local `SDL3.dll` reads the added words.

The paired precision test confirmed fine stick values and four separately bound extra buttons through Steam Input, with the software bridge stopped and HidHide disabled. That October 24 experiment did not change the controller firmware. The optional startup patch below was tested separately.

```text
controller 1.10 -> patched receiver 1.06 -> patched Steam reader -> Steam Input -> game
```

The October test used the receiver patch and a matching Steam reader. The original reader tested then used only the 8-bit fields. Other Steam builds need separate verification. The tester reads the HID report directly and does not require any Steam changes.

## Optional HID startup patch

The following shortcuts apply to a controller with the 1.10 startup patch.

| Startup action | Result confirmed in Windows |
| --- | --- |
| Home alone after shutdown | Native HID, `2DC8:6012` |
| B + Home after shutdown | XInput, `2DC8:310B` |

The owner also tested dock/lift in both modes and reported that each retained its selected mode. Those dock transitions were not independently captured.

The patch changes 21 code bytes and six integrity bytes across two controller application sectors. The version response remains 1.10. Startup selection does not require a bridge or a modified Steam reader. The fine-axis path above still requires the receiver and reader patches.

[Startup patch, write verification and limits](docs/controller-startup.md). The generator below runs offline and accepts only the exact stock 1.10 file. Only the Firmware screen can apply these changes to a supported device. Full images and device backups stay local.

## Measurements

These counts come from the two-minute stock recordings.

| Connection | Windows LX / LY / RX / RY | Steam LX / LY / RX / RY |
| --- | --- | --- |
| Wireless XInput | 13,376 / 13,378 / 15,370 / 15,482 | 8,325 / 8,380 / 9,695 / 9,797 |
| Wired XInput | 15,618 / 15,081 / 17,792 / 18,303 | 9,602 / 9,348 / 11,231 / 11,629 |
| Wireless native HID | 255 / 256 / 255 / 256 | 255 / 256 / 255 / 256 |

The stock wireless HID capture averaged approximately 1,000 report arrivals per second. USB connection returned the controller to XInput. Wired native HID was not established using the tested mode selection.

The 60-second capture used the modified receiver and Steam reader with stock controller firmware.

| Axis | Legacy byte codes | Fine receiver codes | Steam output codes |
| --- | ---: | ---: | ---: |
| LX | 255 | 10,658 | 6,554 |
| LY | 256 | 10,656 | 6,469 |
| RX | 255 | 11,506 | 6,910 |
| RY | 256 | 11,736 | 7,120 |

There were 59,969 physical reports, approximately 1,000.025 arrivals/sec, and no disconnects. Each of PL, PR, L4 and R4 was pressed twice and matched its separate diagnostic binding. No PC interpolation was added.

A later Witcher 3 capture covered 52 minutes 40 seconds and 3,159,783 physical reports. Median host read interval was 0.9994 ms. The 99th percentile was 1.0895 ms. No malformed reports or fine/legacy axis mismatches were found. Three read gaps above 5 ms occurred within a 0.2-second period. The largest was 16.7893 ms. Their cause was not established. See [measurements](docs/measurements.md).

Code counts depend on movement and sampling. They do not establish sensor accuracy or ADC bit depth. Report arrivals, changed stick states, Steam processing frequency and input latency are separate measurements. The receiver patch does not increase the report rate.

## Changes

| Component | Change | Scope |
| --- | --- | --- |
| Controller, optional startup patch | 27 differing bytes, including integrity fields | Application sectors `0x10000` and `0x1C000`; still identifies as 1.10 |
| Receiver | 43 differing bytes, including integrity fields | Application sectors `0xB000` and `0xE000`; still identifies as 1.06 |
| Steam `SDL3.dll` | 296 differing bytes, including PE checksum | Existing 298-byte axis conversion region; exact original hash required |

The firmware version strings are unchanged. Identify a patched build by its hash.

## Files

- [Receiver changes and boot protocol](docs/receiver.md)
- [Controller startup selection patch](docs/controller-startup.md)
- [Native HID report layout](docs/report-format.md)
- [Steam reader patch and local installation](docs/steam-reader.md)
- [Test methods, results and limitations](docs/measurements.md)
- [Restoration and recovery limits](docs/recovery.md)
- [Firmware sources and references](docs/sources.md)
- [Patch generators and offline parser tests](tools/)
- [Capture tools](measurement/)
- [Normalized captures and result files](evidence/)

## Build the patches

Python 3.10 or later is required. Steam parser execution tests require 64-bit Windows and 64-bit Python. The receiver generator uses the Python standard library. The original October Steam generator requires the packages in `requirements.txt`.

```powershell
python -m pip install -r requirements.txt

python tools/patch_receiver.py --input inputs/ultimate2-wireless-receiver-v1.06.dat --output-dir artifacts/receiver

python tools/patch_controller_startup.py --input inputs/ultimate2-wireless-controller-v1.10.dat --output-dir artifacts/controller-startup
python tools/test_controller_startup.py

python tools/build_steam_patch.py --input inputs/SDL3.dll --output-dir artifacts/steam
python tools/test_steam_reader.py original --directory artifacts/steam
python tools/test_steam_reader.py candidate --directory artifacts/steam
```

The generators refuse inputs with a different SHA-256. They write to a separate output directory. They do not flash hardware or replace Steam files. Full manufacturer firmware, controller/receiver backups and Steam DLLs are excluded from this repository. [Source URLs and hashes](docs/sources.md) identify the required inputs.

The receiver output is a raw application payload for flash base `0x5000`. It is not an OEM `.dat` update package. The Firmware screen accepts only the built-in change and matching original backup.

The controller startup generator also writes raw application payloads, including an unmodified stock copy. Neither output is a complete device backup or an OEM update package. It does not write to the controller.

## Compatibility limits

Only the hardware and binary hashes recorded here were tested. Both working devices returned to their stock programs. Recovery from an interrupted write or an application that cannot enter the bootloader remains untested.

Steam updates can replace the patched reader. A different DLL hash requires a separate review. The player reported working rumble during the Witcher session. Rumble timing, motion controls and battery life were not measured. The independent button test used a separate diagnostic layout.

Receiver firmware writing can leave the receiver unusable. Preserve the original contents before writing and review the recovery limits before attempting a hardware change.

The controller startup patch was written and verified on one unit. A stock sector rewrite passed first. Recovery through the normal software command was tested. Hardware-button recovery and recovery from an unusable application were not established. See [controller recovery limits](docs/recovery.md#controller).
