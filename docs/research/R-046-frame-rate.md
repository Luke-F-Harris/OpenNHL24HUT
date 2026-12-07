# R-046: A higher frame rate

Task: T-139. Date: 2026-12-07. Time spent: 1 session (four game runs).
Unknowns addressed: none of U1 to U11.

## Question
Can the game produce more than 60 frames a second, aiming at 144, with the game still at its
normal speed? Owner: "Yes its 60 in game. Try to do 144."

## Answer in short
- **Yes, above 60; not a steady 144.** One emulator setting, `GPU.vblank_frequency` 60 to 144
  (how often the pretend PS4 screen refreshes), gives **about 108 to 118 frames a second in
  play** and 144 in the menus seen. Confirmed.
- **The game runs at normal speed.** The game clock against real time is the same at 60 and 144.
  Confirmed.
- **The setting is kept** on this PC, in `.local\emu\user\config.json`. No code, patch or
  emulator change was made. The game folder was not touched.
- A steady 144 was not reached: in play about 1 frame in 4 or 5 takes two screen refreshes.

## Method
1. Four runs with the real server and `NHLPORT_DIAG=1`, started with the `game-test` skill
   (which uses `run-game.ps1 -Network -Identity`, as the owner plays). Emulator build 8e78e111.
   - Play Now, CPU against CPU (20-minute periods on the clock), at 60 and at 144.
   - Squad Battles, first opponent, 2-minute periods, no buttons pressed in play, at 144 and
     at 60.
2. Frame rate: `nhl24_diag.log` (10-second summaries) and `nhl24_frames.csv` (one row per
   frame shown) in `EMU\user\log\`. A "frame" here is one the game rendered and handed to the
   screen; the emulator makes no in-between frames.
3. Speed: 20 screenshots about 2.85 s apart, the clock cut out of each and set beside the
   file's write time (`.local\research\fps\clock.ps1`).
4. Distinct frames: 12 frames saved in a row (file `captures\screenshot`), camera movement
   measured between neighbours (`.local\research\fps\shift.py`).
5. Copies of the logs: `.local\research\fps\` (`r60`, `r144`, `sq60r`, `sq144r`). Pictures:
   `.local\agent-test\20261207-192144Z`, `-192845Z`, `-193813Z`, `-194728Z`.

## Evidence

### Screen and present mode (confirmed)
- The window opened on the primary screen, which is the 4K screen at 144 Hz on the RX 7900 XTX
  (checked with `MonitorFromWindow` in the first two runs; window 1280x720, windowed).
- The settings ask for present mode Mailbox; the driver does not offer it and the emulator
  falls back to **Fifo** (each frame waits for the real screen's refresh).
- `sceVideoOutSetFlipRate`: the game asks for 60 Hz in play and 30 Hz in menus, replays and
  cutscenes. The emulator ignores this (`ignore_flip_rate` true), as before.

### Frame rate
| Where | at 60 | at 144 |
|---|---|---|
| Squad Battles, play | 59.9 (127 s) | 107.9 (156 s), 68% of frames in one refresh |
| Squad Battles, stoppages and replays | 60.0 (20 s) | 112.4 (73 s) |
| Play Now CPU, play | 59.9 (72 s) | 116.1 (216 s), 78% in one refresh |
| Play Now CPU, stoppages and replays | 54.4 (30 s) | 77.8 (81 s) |
| Menus (10-second windows seen) | 60 | 144 |

- In steady play at 144 the middle frame time is 7.1 to 7.2 ms (144 a second) and the slowest
  1% about 15.3 ms (two refreshes). Frames over 20 ms: about 1.4% in play.
- At 144 the emulator's graphics command thread used 80 to 91% of one processor core, and the
  graphics card was 40 to 63% busy. **Likely** that one thread is the limit.

### Speed (game clock seconds per real second)
| Match | at 60 | at 144 |
|---|---|---|
| Squad Battles (2-minute periods) | 9.996 | 9.98 |
| Play Now | 6.69 | 6.68 |

- Opening cutscene before the first faceoff (time between the game's two flip-rate requests):
  8.50 s at 60, 8.36 s at 144.
- Instant replay at 144: its timeline number advanced 0.99 a second (assumed to be seconds;
  not measured at 60).
- Camera movement was seen between every pair of 12 saved frames, so frames are not repeats of
  the one before (**likely** for all of play; one burst measured).

### Menus, replays, cutscenes (confirmed for what was looked at)
Main menu, HUT hub, Squad Battles opponent list, team selection, pause menu, instant replay,
a faceoff and a goal sequence showed nothing wrong in the pictures. The grainy menu
background videos look the same at 60 and at 144. All four runs closed with exit code 0; no
"Device lost" and no freeze.

## Conclusion
- Frame rate in play: before 60, after about 110 (confirmed). A steady 144: not achieved.
- Clock at normal speed: confirmed. Players' motion at normal speed: **likely** (clock,
  cutscene length and replay timeline agree; skating speed was not measured by itself).
- No patch or emulator change was needed to pass 60. The setting names in the game binary
  (`MaxSimFps`, `ForceSimRate`, `TargetFpsIs60` and others) were not used; what they do is
  still unknown.

## What was changed, and how to undo it
- `C:\code\OpenNHL24HUT\.local\emu\user\config.json`: `"vblank_frequency"` 60 to **144**. That
  is the only difference from the file before the task (a copy of that is
  `.local\research\fps\config-before.json`).
- Undo: close the game, set the number back to 60.
- It stays: `run-game.ps1` rewrites the file but keeps this value (seen over two runs at 144),
  and `build-emulator.ps1` does not replace an existing `config.json`. A new, empty `.local`
  folder would start at 60 again. It is not in the repository, because the right number depends
  on the screen.

## Consequences
- The owner's own play decides whether it feels better. Because a missed frame waits a whole
  extra refresh, motion at about 110 on a 144 Hz screen can look uneven. Things to try, each
  the owner's to change:
  - FreeSync (screen and AMD software) and Windows "variable refresh rate", if the screen has
    it. Whether it takes effect for this window is unknown.
  - `vblank_frequency` 120 with the 4K screen set to 120 Hz in Windows: probably steadier;
    not tried.
- Nothing needs changing on the PC for the result above.
- Proposed follow-up (not added), only if the owner wants a steady 144: a spike on the
  emulator's graphics command thread (profile where its time goes). Size: large, and success
  is uncertain.

## Not done / unknown
- How it feels to play: controls, input delay, sound. Needs the owner.
- A whole match at 144 (about 4 minutes of play per mode were watched), goals scored by the
  player, fights, shootouts, intermissions, saving a result.
- The window on the 1080p 60 Hz screen, and full screen: not tried. With Fifo the 60 Hz screen
  would be expected to hold the rate to 60; whether speed stays normal there is unknown.
- Frame rate with diagnostics off (all measurements had them on).
