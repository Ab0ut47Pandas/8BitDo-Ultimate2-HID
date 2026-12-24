# Ultimate 2 Lab

[Download Windows x64 v0.2.0](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.2.0) or see the [test guide](START%20HERE.txt).

## Firmware

Select **Firmware** or start `Ultimate2Lab.exe --firmware`. [Setup and file format](../docs/firmware-backups.md) cover both USB configurations, the 128 KiB backup and its limits. The app uses only the normal vendor version and bounded read requests. It cannot write firmware or enter boot mode.

The build tests cover interface selection, request and response framing, unknown inputs, cancellation, invalid backups and navigation. For an additional offline test with your own four private 128 KiB readbacks, use `python lab/tests/check_backups.py --help`. This test compiles only the backup logic and an in-memory reader. It exercises successful identification, interrupted and mismatched reads, failed integrity checks, cancellation, repeated saves, and corruption of the saved image or manifest. No device or network access is needed.

## Stock vs. patched

Select **Stock vs. patched** or start `Ultimate2Lab.exe --compare`. Pick LX, LY, RX or RY. Hover over either plot to read both fields at the same report. Esc returns to the dashboard. A connected controller keeps reporting while the chart is open. The chart uses a recorded example. Your own count and rate appear below it. The comparison is available between recordings.

![Matched reports from a left-stick sweep](../docs/stock-vs-patched.png)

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

The first command compiles and runs the replay checks. The second also writes an allowlisted ZIP and SHA-256 file in `artifacts`. The executable is unsigned. The tests create off-screen previews and a simulated partial export under the build's test directory. They check the embedded samples against the raw captures and switch between the dashboard and comparison without opening a device.

## Input and timing

- Wireless HID uses a shared, read-only handle to a 34-byte gamepad collection with VID/PID `2DC8:6012`. The [report layout](../docs/report-format.md) defines the offsets. All four source words must agree with the standard bytes and at least one must be nonzero. A rejected extension uses the four bytes. Format transitions reset the displayed per-axis code counts and never count as stick motion.
- The XInput option appears when Windows lists `2DC8:310B` and at least one active XInput slot. Windows does not establish a physical identity for each slot here. Choose the slot by moving the intended controller. XInput exposes signed 16-bit stick fields and cached state. Host sampling may miss transitions. Neither the sampling loop frequency nor its sample count is reported as a device polling rate.
- Live rates count events in the trailing second. The summary divides adjacent changes by elapsed time between the first and last sample. HID read frequency uses one fewer interval than samples. A change in several axes at once counts once. The 40-second average includes periods with no requested motion. The summary also lists one-second buckets relative to Record. The final bucket of a partial run can cover less than one second.
- Captures use Stopwatch timestamps. CSV times are microseconds relative to the start of recording. Y increases downward. In XInput the Y sign is inverted with integer arithmetic, so a value of +32768 is possible. The HID hat is the low nibble of byte 1. XInput uses -1 for the hat and stores D-pad directions in the button mask. HID button bits in the CSV are the little-endian integer from bytes 8–10.
- The input tester does not query firmware. Only the separate Firmware screen initiates a version and backup check. No Steam changes, firmware writes, network requests or background service are needed.

## Test record

The regression suite checks the original 119,982-report stock run, the 59,969-report receiver experiment and [three December traces](../docs/wireless-stall.md). It also checks mismatched fields, XInput labelling, empty time windows and the partial results ZIP. The replay clock uses captured timestamps. Windows may batch the display of samples.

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
