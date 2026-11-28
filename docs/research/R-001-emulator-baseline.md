# R-001: Baseline match with our emulator build

Task: T-013. Date: 2026-11-28. Time spent: 1 of 2 sessions.
Unknowns addressed: U10.

## Question

Does our v0.9.5 build run the game as well as the installed 0.9.2b (U10), using its own
`user\` folder, without writing to the game folder?

## Method

1. Emulator: commit `035d65c9d0eed56275c8775a105df61298aa1835`, built with
   `scripts\build-emulator.ps1` into `.local\emu`; networking off.
2. Agent: `scripts\snapshot-game.ps1 -Save` before the owner's run.
3. Owner: `scripts\run-game.ps1`, main menu, one Play Now match with the shortest
   periods to the final horn, back to the main menu, quit; reports what was seen. Settings were
   the emulator's release template (1920x1080 internal size, windowed).
4. Agent: read `.local\emu\user\log\shad_log.txt`, run
   `scripts\snapshot-game.ps1 -Compare`, check the installed `user\` write times and the
   new files under `.local\emu\user`.

## Evidence

Owner's report, 2026-11-28 (frame rate judged by eye with the on-screen counter):

- Main menu reached: yes. Match completed: yes.
- Crash, hang, black screen or visual faults: "some low framerate initially, but
  probably normal. Some frame drops, but played at 60 fps for a lot of it." No crash,
  hang, black screen or visual fault was mentioned.
- Frame rate against 0.9.2b: "About same, maybe higher? It was sitting at 60 for a lot."
- Asked afterwards about textures, jerseys, ice and menus: "Everything looked
  normal. We can revist that in the future if I notice anything."
- `run-game.ps1` printed "the emulator ended with exit code 0" (screenshot).

Emulator log `.local\emu\user\log\shad_log.txt` (run started 15:02, last write 15:11):

- Line 40: `App Version: 01.60`.
- Line 49: revision `hut-local ... g035d65c9`, `running CUSA37933`. The `Revision` line
  gives the full pinned commit. The describe text reads `v0.9.2-21`; the commit is the
  one tagged `v0.9.5`.
- `Critical`: no line.
- `isConnectedToNetwork: false`, `isShadNetEnabled: false`, "shadNet disabled globally
  we are in offline mode"; the replay-compression memory patch was applied.

Game folder and user folders:

- `snapshot-game.ps1 -Compare` after the run: exit 0, unchanged (9949 files). This
  covers the installed `user\` folder; its newest write is from 2026-11-27.
- New under `.local\emu\user`: save files in `home\1000\savedata\CUSA37933\Profile0\`
  (written during the run), the log, shader cache and `play_time.txt` (0:09:12).

Error-level log lines (not one of the checks), our run against the installed copy's last
log (0.9.2b, read only). The installed log is much shorter (1,464 lines against 5,393),
and what was played in it is not known, so counts cannot be compared directly.

| Error lines | 0.9.2b | ours |
|---|---|---|
| all | 192 | 572 |
| graphics (`Render.Vulkan`, "image format Bc5/Bc6 ... not supported") | 4 | 266 |
| file open or lookup (`Kernel.Fs`) | 102 | 164 |
| module loading (`Core.Linker`) | 23 | 23 |
| `Lib.Ssl2` and `Lib.Http` placeholder calls | 41 | 91 |

## Conclusion

| Check | Result |
|---|---|
| Main menu reached | pass |
| Match completed, no crash | pass |
| Log: `App Version: 01.60` | pass |
| Log: `running CUSA37933` | pass |
| Log: no `Critical` line | pass |
| Game folder unchanged, including installed `user\` | pass |
| New save and log files under `.local\emu\user` | pass |

- U10, builds from source on this PC: **confirmed** (T-012).
- U10, plays an offline match as well as 0.9.2b: **confirmed** for one match, by the
  owner's judgment. Frame rate was not measured.
- Emulator commit: `035d65c9d0eed56275c8775a105df61298aa1835`.
- Gate after M1: **continue** (all M1 tasks pass); confirmed by the owner 2026-11-28.

## Consequences

- No change to ADR-0007: the branch stays on v0.9.5.
- For T-020: the log shows the game calling the emulator's HTTPS and TLS functions even
  offline (`sceSslInit`, `sceHttpsLoadCert`, `sceHttpsSetSslCallback`), and those are
  placeholders in this emulator. What the game uses them for is **unknown**.
- The graphics error lines also occur in 0.9.2b and no visual fault was reported. Why
  there are more of them here is unknown; revisit only if a visual fault appears.

## Not done

Only one match was played. Longer sessions, other modes, and a measured frame-rate
comparison were out of scope.
