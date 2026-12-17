# Deferred tests

Tests that were not run when their phase ended. None of them blocks the next phase. Run them during
Phase 6 (spec §8.7) on a real phone, or earlier if a related bug shows up.

## From Phase 2 — Wi-Fi link (closed 2026-12-16)

Phase 2 was checked on the Android emulator against `GamePad.Host --log-only`. Pairing with a code,
connecting, keys, mouse, holds, and releasing keys when the app dies all worked. The average
round-trip time was 1.4 ms, but over loopback, not Wi-Fi.

Setup: the phone and the PC on the same Wi-Fi network, with the steps in the README under
"Testing the Wi-Fi link".

| # | Test | How | Expected | Result |
| - | ---- | --- | -------- | ------ |
| 2.1 | Pair with the QR code | Host: `p`. App: **Scan QR code** | The camera asks for permission once, reads the code, and the PC appears under "Your PCs" | |
| 2.2 | Wrong code is refused | Enter a wrong code by hand | "Wrong pairing code" message; the host closes the pairing window | |
| 2.3 | mDNS discovery | Start the host without `--no-mdns` and open the app | The PC appears under "Pair a PC" and its dot turns green once paired | |
| 2.4 | Address follows DHCP | Change the PC's IP (or reconnect it to Wi-Fi) and reopen the app | The stored address updates and Connect works | |
| 2.5 | Latency over real Wi-Fi | Connect and leave the pad open for 1 minute | Average and p95 RTT recorded here. Target (spec §9.5): 8–15 ms end to end, no spike above 30 ms | |
| 2.6 | Phone goes to sleep | Hold a key, press the power button | The key is released on the PC within 0.5 s; the session ends | |
| 2.7 | App goes to background | Hold a key, press Home | The key is released on the PC | |
| 2.8 | Reconnect | After 2.6 or 2.7, reopen the app and tap Connect | The session starts again without pairing | |
| 2.9 | Wi-Fi drops | Turn Wi-Fi off on the phone while holding a key | The key is released on the PC within 0.5 s | |
| 2.10 | Firewall prompt | First run of the host on a fresh PC | Windows asks; allowing private networks is enough | |
| 2.11 | Removed device | Host: `r` to remove the phone, then Connect in the app | "This PC no longer knows this phone. Pair again." | ✅ 2026-12-16 (emulator) |

## From Phase 3 — touch controls (2026-12-16)

Checked on the emulator, including real multi-touch injected through the kernel input device: both
built-in layouts lock to their orientation; hold, tap, toggle and combination keys; click,
double-click and drag lock; trackpad movement with and without acceleration; two-finger scroll; drag
and drop (left button held while moving); three keys held and released in any order; keys released
when the notification shade opens. These need a real phone and a game:

| # | Test | How | Expected | Result |
| - | ---- | --- | -------- | ------ |
| 3.1 | 30-minute game session (spec §8.4 exit criterion) | Play HITMAN with the Shooter layout for 30 minutes | No stuck key or button; movement and camera keep up | |
| 3.2 | Frame rate | Developer options → Profile HWUI rendering, while pressing keys and using the trackpad | Bars stay under the 16 ms line (60 FPS) | |
| 3.3 | Five fingers | Hold W + Shift + Space with three fingers, use the trackpad and Left with two more | All five act together | |
| 3.4 | Trackpad feel | Move the camera in a game and the cursor on the desktop | Speed feels right; note any sensitivity change wanted | |
| 3.5 | Haptics | Press keys and buttons | A short vibration on each press | |
| 3.6 | Screen stays on | Leave the pad open without touching it for 5 minutes | The screen does not turn off | |
| 3.7 | Phone call or alarm during play | Hold a key, then receive a call (or let an alarm ring) | The key is released on the PC | |
