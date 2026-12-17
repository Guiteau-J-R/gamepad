# Phase 1 — game compatibility check

Goal (spec §8.2): confirm that input injected by the Windows engine works in the target games, with
and without administrator rights, **before** building the phone side.

## How to run

```powershell
cd windows
dotnet build GamePad.slnx -c Release

# 1. Sanity check in Notepad (takes 6 s)
dotnet run --project tools/GamePad.Replay -c Release -- notepad-typing.gpr

# 2. In each game: start the game, load into a level where you can move, then run
dotnet run --project tools/GamePad.Replay -c Release -- game-controls.gpr
#    and click into the game window during the 5 s countdown.

# 3. Same as 2, from a terminal opened with "Run as administrator"
```

Add `--dry-run` to see what a script does without injecting anything. Press Ctrl+C at any time:
every held key and button is released on exit.

**Click into the target window during the countdown.** The tool will not type into the terminal it
was started from: if that window still has focus when input starts, the run stops (exit code 4)
and nothing is sent to it.

`game-controls.gpr` does, in order: walk forward while turning right (W + mouse), sprint (Shift + W),
strafe (A, D), jump / crouch / interact (Space, Ctrl, E), hold left click while moving the mouse,
right click, middle click, scroll up/down, side buttons 4 and 5. Edit the script to match a game's
bindings; the format is documented at the top of `windows/tools/GamePad.Replay/ReplayScript.cs`.

## Results

Fill in one row per game and per mode. ✅ works · ⚠️ partly · ❌ ignored

| Game | Launcher / anti-cheat | Replay elevated? | Keys (WASD, Space, Ctrl, E) | Mouse look | Left/right click | Middle, 4, 5 | Scroll | Notes |
| ---- | --------------------- | ---------------- | --------------------------- | ---------- | ---------------- | ------------ | ------ | ----- |
| HITMAN World of Assassination | | No | ✅ | ✅ | ✅ | ✅ | ✅ | 2026-12-16: pass without administrator rights; camera speed felt right |
| GTA V (story mode) | | No | | | | | | |
| GTA V (story mode) | | Yes | | | | | | |
| Minecraft (Java) | | No | | | | | | |
| Minecraft (Java) | | Yes | | | | | | |

Do **not** test in online modes protected by anti-cheat (e.g. GTA Online): injected input is visible
to anti-cheat software, and the result is not worth the account risk.

## What to look for

- **Nothing happens at all** in a game but Notepad works: the game probably runs elevated (try the
  elevated row) or filters injected input.
- **Keys work but the camera does not turn**: the game reads raw mouse input in a way that ignores
  relative `SendInput` moves. Note it; this is the case the hardware receiver (spec §10) solves.
- **Camera turns too fast or too slow**: expected. Sensitivity is set on the phone (Phase 3); with
  Windows' "Enhance pointer precision" on, desktop cursor speed also differs from in-game speed.
- **A key stays pressed after the script**: a bug — please note the game and the step.

## Known limitation: keyboard layout

Keys are sent by **physical position** (scan code), which is what games expect: "W" in the protocol
is the key above "S", i.e. **Z on an AZERTY keyboard**. In games this is usually what you want,
since default bindings follow positions. Text typed by `notepad-typing.gpr` comes out differently
on AZERTY. The phone editor must therefore show labels for the PC's layout (planned for Phase 2, see
`protocol/PROTOCOL.md` §3).
