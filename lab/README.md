# Ultimate 2 Lab

[Download the Windows x64 beta](https://github.com/Ab0ut47Pandas/8BitDo-Ultimate2-HID/releases/tag/v0.1.0-beta.1) or see the [test guide](START%20HERE.txt).

## Build

Run from the repository root on Windows x64. The build uses Python 3, the C# compiler from an installed .NET SDK and the .NET Framework 4.8 runtime assemblies. The development machine used Python 3.13, SDK 10.0.400 and Framework 4.8.1. No Python packages or network access are required.

```powershell
python lab/build.py --test-only
python lab/build.py
```

The first command compiles and runs the replay checks. The second also writes an allowlisted ZIP and SHA-256 file in `artifacts`. The executable is unsigned. The tests create two off-screen preview images and a simulated partial export under the build's test directory.

## Input and timing

- Wireless HID uses a shared, read-only handle to a 34-byte gamepad collection with VID/PID `2DC8:6012`. The [report layout](../docs/report-format.md) defines the offsets. All four source words must agree with the standard bytes and at least one must be nonzero. A rejected extension uses the four bytes. Format transitions reset the displayed per-axis code counts and never count as stick motion.
- The XInput option appears when Windows lists `2DC8:310B` and at least one active XInput slot. Windows does not establish a physical identity for each slot here. Choose the slot by moving the intended controller. XInput exposes signed 16-bit stick fields and cached state. Host sampling may miss transitions. Neither the sampling loop frequency nor its sample count is reported as a device polling rate.
- Live rates count events in the trailing second. The summary divides adjacent changes by elapsed time between the first and last sample. HID read frequency uses one fewer interval than samples. A change in several axes at once counts once. The 40-second average includes periods with no requested motion. The summary also lists one-second buckets relative to Record. The final bucket of a partial run can cover less than one second.
- Captures use Stopwatch timestamps. CSV times are microseconds relative to the start of recording. Y increases downward. In XInput the Y sign is inverted with integer arithmetic, so a value of +32768 is possible. The HID hat is the low nibble of byte 1. XInput uses -1 for the hat and stores D-pad directions in the button mask. HID button bits in the CSV are the little-endian integer from bytes 8–10.
- No firmware version query, Steam library change, firmware write, network request or background service is needed. Closing the app ends the reader. A field width or count of observed codes cannot determine sensor resolution or input latency.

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
