# Ultimate 2 Lab 0.4.0

Start with the [setup checklist](../docs/checklist.md). Lab embeds this same file so the checklist also works offline. Checkmarks live in memory and never enable a flash command. See [the December live test](../docs/live-test.md) for the paired results.

Read [the install and restore guide](../docs/install-restore.md) before opening the firmware screen. The separate 0.2.0 release remains read-only.

## Steam

Open **Steam** or start `Ultimate2Lab.exe --steam` for a read-only compatibility check. Installation and restoration are explicit operations with separate reviews. [Reader support and risks](../docs/steam-input.md).

## Firmware

Select **Firmware** or start `Ultimate2Lab.exe --firmware`. This release can enter update mode, write two application sectors and restore a verified original. The [0.2.0 backup format](../docs/firmware-backups.md) still applies.

The build tests cover interface selection, request and response framing, unknown inputs, cancellation, invalid backups and navigation. For an additional offline test with your own four private 128 KiB readbacks, use `python lab/tests/check_backups.py --help`. This test compiles only the backup logic and an in-memory reader. It exercises successful identification, interrupted and mismatched reads, failed integrity checks, cancellation, repeated saves, and corruption of the saved image or manifest. No device or network access is needed.

## Stock vs. patched

Select **Stock vs. patched** or start `Ultimate2Lab.exe --compare`. Pick LX, LY, RX or RY. Hover over either plot to read both fields at the same report. Esc returns to the dashboard. A connected controller keeps reporting while the chart is open. The chart uses a recorded example. Your own count and rate appear below it. The comparison is available between recordings.

![Matched reports from a left-stick sweep](../docs/screenshots/01-stick-comparison.png)

At build time [reference.py](reference.py) reads the [paired HID and Steam files](../evidence/direct-steam/) and the [stock capture](../evidence/wireless-hid/). It embeds four 100-report excerpts and full-run statistics in the executable. The plots use the same movement, timestamps and vertical scale within each pair. Each step holds one value until the next report. The standard byte is drawn at the center of its 256-unit bin. X is oriented like the dashboard. Hover labels retain the actual byte and signed fine values.

| Axis | First data row, zero-based | Standard / fine values in excerpt | Standard / fine values in 60 s | Modified Steam output in 60 s |
| --- | ---: | ---: | ---: | ---: |
| LX | 30,346 | 5 / 61 | 255 / 10,658 | 6,554 |
| LY | 16,594 | 5 / 74 | 256 / 10,656 | 6,469 |
| RX | 14,732 | 7 / 84 | 255 / 11,506 | 6,910 |
| RY | 34,074 | 7 / 36 | 256 / 11,736 | 7,120 |

We chose short sweeps that make the difference visible. The bars and ratio use the full minute of 59,969 paired reports, including idle periods. Each ratio divides distinct fine codes by distinct standard codes on the selected axis. The original fields were preserved on the patched receiver. Their full-run counts also matched a separate 120-second stock test. The Steam bar uses game-facing XInput reads from the same minute with the modified reader. The app cannot predict a user's results or infer accuracy, latency or support in other Steam builds.

HID exports include a separate table with the recorded and reference counts. A dash means the capture lacked a continuous, validated fine stream. The app never synthesizes missing fine values from standard input.

## Build

Run from the repository root on Windows x64. The build uses Python 3, the C# compiler from an installed .NET SDK and the .NET Framework 4.8 runtime assemblies. The development machine used Python 3.13, SDK 10.0.400 and Framework 4.8.1. No Python packages or network access are required.

```powershell
python lab/build.py --test-only
python lab/build.py
```

The default build runs the public replay, backup and UI tests without opening hardware. It also embeds the six sections from `docs/checklist.md` in the Windows executable. Keep each step on one line starting with `- [ ] `. The guide shows those items as clickable checkboxes. The second command also creates a Windows ZIP and a SHA-256 file under `artifacts`. The package uses an explicit list of files.

To test the Steam file operations, run `python lab/build.py --test-only --steam-check CLIENT OCTOBER DECEMBER`. CLIENT is the Steam installation folder. OCTOBER and DECEMBER are local folders each containing `original/SDL3.dll` and `candidate/SDL3.dll` from the verified replays. The harness uses the client folder only for identification and copying steam.exe into its disposable fixture. The tests never start Steam or write to that installation. The test entry point is compiled separately. Normal builds use the embedded differences and require no Valve binaries.

The full offline maintenance suite also needs four local lower-image readbacks. To run it, use `python lab/build.py --test-only --readbacks PATH`. The directory must have exactly one subdirectory matching each pattern below, each containing a 131,072-byte `lower.bin`. These are the images before and after the original return to stock. They are deliberately excluded from the repository and ZIP.

| Image | Folder pattern |
| --- | --- |
| Controller modified | `*-controller-before` |
| Controller stock | `*-controller-after` |
| Receiver modified | `*-receiver-before` |
| Receiver stock | `*-receiver-after` |

The maintenance suite compares serialized write plans, simulates flash operations and injects faults. See [test coverage](../docs/validation.md).

## Input and timing

- Wireless HID uses a shared, read-only handle to a 34-byte gamepad collection with VID/PID `2DC8:6012`. The [report layout](../docs/report-format.md) defines the offsets. All four source words must agree with the standard bytes and at least one must be nonzero. A rejected extension uses the four bytes. Format transitions reset the displayed per-axis code counts and never count as stick motion.
- The XInput option appears when Windows lists `2DC8:310B` and at least one active XInput slot. Windows does not establish a physical identity for each slot here. Choose the slot by moving the intended controller. XInput exposes signed 16-bit stick fields and cached state. Host sampling may miss transitions. Neither the sampling loop frequency nor its sample count is reported as a device polling rate.
- Live rates count events in the trailing second. The summary divides adjacent changes by elapsed time between the first and last sample. HID read frequency uses one fewer interval than samples. A change in several axes at once counts once. The 40-second average includes periods with no requested motion. The summary also lists one-second buckets relative to Record. The final bucket of a partial run can cover less than one second.
- Captures use Stopwatch timestamps. CSV times are microseconds relative to the start of recording. Y increases downward. In XInput the Y sign is inverted with integer arithmetic, so a value of +32768 is possible. The HID hat is the low nibble of byte 1. XInput uses -1 for the hat and stores D-pad directions in the button mask. HID button bits in the CSV are the little-endian integer from bytes 8–10.
- The input tester does not query firmware. Only the separate Firmware screen initiates a version and backup check. No Steam changes, firmware writes, network requests or background service are needed.

## Test record

The regression suite checks the original 119,982-report stock run, the 59,969-report receiver experiment, the [40,001-report replay](../docs/round-trip.md) and [three December traces](../docs/wireless-stall.md). It also checks mismatched fields, XInput labelling, empty time windows and the partial results ZIP. The replay clock uses captured timestamps. Windows may batch the display of samples.

After the [physical rollback](../docs/recovery.md), the app read wired XInput and then wireless HID on the same pair. An early stop saved 18,903 input reports. A separate completed 40-second HID run produced the following values.

| Measurement | Stock receiver 1.06 and controller 1.10 |
| --- | ---: |
| HID reads | 40,001 |
| Host reads/s | 1,000.025 |
| Median / p99 / max interval in ms | 1.000 / 1.109 / 4.785 |
| Stick changes across the entire run | 9,289 |
| Most changes in a one-second bucket | 779 |
| Codes LX / LY / RX / RY | 255 / 256 / 255 / 256 |
| Fine reports / rejected extensions | 0 / 0 |
| Sensor changes | 5,067 |
| Peak LT / RT | 255 / 255 |
| PL / PR / L4 / R4 presses | 1 / 1 / 1 / 1 |

The full capture was checked against the summary by decoding the original report bytes separately. The recording stayed local. These results are from one unit. The earlier intermittent wireless fault remains unexplained.
