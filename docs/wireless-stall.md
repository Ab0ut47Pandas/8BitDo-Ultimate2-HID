# Wireless input stall, December 23, 2026

The stick-following RGB lagged on the handheld. Steering in Star Wars Galactic Racer also lagged. The player reported that the controller worked normally over USB. Wireless input later returned after connection and mode changes. Both firmware patches were still installed when it recovered.

| Capture | Seconds | HID reads | Stick changes, fine | Stick changes, standard | Sensor changes |
| --- | ---: | ---: | ---: | ---: | ---: |
| [During symptoms](../evidence/wireless-stall/stall.csv.gz) | 14.284 | 14,285 | 13 | 10 | 0 |
| [Later gameplay](../evidence/wireless-stall/moving.csv.gz) | 21.991 | 21,993 | 7,590 | 4,472 | 2,746 |
| [Sticks centered](../evidence/wireless-stall/idle.csv.gz) | 24.989 | 24,991 | 0 | 0 | 3,238 |

The receiver kept delivering about 1,000 reports per second in all three captures. During the incident, only 26 consecutive report pairs differed in any byte. The longest interval between reads was 1.7753 ms. The added axis fields agreed with the original four bytes throughout. Both sets of stick fields rarely changed.

In the idle capture the sticks stayed centered while bytes 15–26 kept changing. Those bytes can help distinguish two recordings with similar stick counts. Their behavior alone cannot diagnose a freeze.

The records contain relative timestamps at 10,000,000 ticks per second and 34-byte HID input reports. The stall trace starts at the first nonnegative timestamp and ends at a disconnect. Each change count compares two adjacent reports. There was no synchronized camera or mechanical input reference. Movement differed across these windows.

## What we could verify

The repeated values were already present in Windows HID input. We cannot tell whether they originated in the handheld, radio link, receiver or another part of the system. The cause of the lighting delay is also unknown. The controller and receiver were restored to stock **after** wireless operation had resumed. A successful restore does not show that either patch caused or fixed the problem.

## Comparing another controller

1. Run the 40-second test once while the controller works normally. Keep other controllers disconnected.
2. If the problem recurs, start a second recording before reconnecting anything. Keep moving both sticks during the circle phase even if the dots stop. Note whether the lights also stall.
3. Compare the same seconds in both summaries. A lower code count alone can come from a shorter sweep. A long stretch of identical stick and sensor data during deliberate movement is worth investigating.
4. Record mode, receiver location, connection changes and any relevant software settings alongside the ZIP. The app cannot measure physical latency, radio loss or what a game read.

See [report layout](report-format.md) and [restore verification](recovery.md).
