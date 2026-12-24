# Ultimate 2 Lab test record

## 0.4.0

See the [combined controller, receiver and Steam test](live-test.md). The release adds a six-page checklist shared between the app, GitHub and the extracted ZIP. The UI tests check navigation, the initial checkbox state, isolation from the firmware plan and disabled controls during writes and Steam review.

The release build was tested offline against four verified lower-image readbacks and disposable copies of both supported Steam readers. The previous device restore results below are from the earlier separate tests.

## 0.3.0

The hardware tests used 0.3.0-private.1. See [installation and restoration on both devices](round-trip.md). The public 0.3.0 rebuild retains the same transaction logic, device checks, patch data and expected hashes. The build label, replay display, packaging, tests and documentation changed. I ran the public build through offline tests with the saved images. I did not repeat a physical write with the rebuilt executable.

## USB restart test

One Ultimate 2 Wireless for PC and one included 2.4 GHz receiver. The local test runner used the app's backup, update transport and verification code. Compiling with REHEARSAL_ONLY disables the command submission method. The desktop UI was tested separately with simulated devices.

| Component | Reported version | UTC date | Two full backup reads | Normal, update mode and normal again | Elapsed including backup |
| --- | --- | --- | --- | --- | --- |
| Controller | 1.10 | 2026-12-24 | Identical | Three stock matches | 36 s |
| Receiver | 1.06 | 2026-12-24 | Identical | Three stock matches | 117 s |

Each comparison covered bytes 0 through 131071 inclusive. Both returned to their original normal USB interfaces. No erase or program requests were sent during these checks. The app stores the full verification digests in local maintenance logs.

## Offline checks

The installation and restoration plans each matched the SHA-256 of the 194 ordered reports from the previously reviewed plan for the same device and direction. The NOR model checked the two erases, page and sector boundaries, full sector readbacks, the complete lower image and the simulated normal-mode result.

| Plan | Erase and program commands | Simulated interruptions before and after commands |
| --- | ---: | ---: |
| Controller install | 194 | 388 |
| Controller restore | 194 | 388 |
| Receiver install | 194 | 388 |
| Receiver restore | 194 | 388 |

The software stopped on all 1,552 injected failures without restarting the model. Separate checks covered a wrong device, changed normal or update image, a short read, failed acknowledgement, corrupt sector, unrelated data change, failure after restart, missing or damaged stock backup, interruption marker and UI confirmation. These checks do not establish hardware recovery after power loss.
