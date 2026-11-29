# R-003: First run with networking on, still signed out

Task: T-026. Date: 2026-11-28. Time spent: 1 of 1 session.
Unknowns addressed: U1.

## Question
With the emulator's network switch on, the guard and firewall active, and the user still
signed out, what does the game try to reach, and does anything get past the guard?

## Method
1. `scripts\start.ps1`: backs up the saves, adds the firewall rules, starts the server.
2. `scripts\run-game.ps1 -Network`: saves a game folder listing, switches on
   `connected_to_network` and `hut_local_mode` (shadNet and UPnP off, redirect table
   empty), runs the game, switches the network off again, keeps the log in
   `.local\logs\emulator`, runs `net-report.ps1 -AllowDenied` and compares the game
   folder.
3. Owner: wait one minute at the main menu, select Hockey Ultimate Team, note exactly
   what appears, back out, quit.
4. `scripts\stop.ps1`.

Afterwards, on the kept log: `net-report.ps1 -Log <log> -AllowDenied`,
`snapshot-game.ps1 -Compare`, and text searches for `[HutNet]`, `ea.com`, `https://`,
`[Lib.Np` and `[Lib.Http]`.

## Evidence
Log: `.local\logs\emulator\20261129-004703-788Z.log` (1523 lines). Emulator
`hut-local` at `7881f03a`, app version 01.60. Startup lines: network on, shadNet off,
`hut_local_mode` on. No `Critical` line; the emulator ended with exit code 0.

### On screen (owner's screenshot)
After selecting Hockey Ultimate Team: "SIGN IN REQUIRED. In order to connect to the EA
servers your account for PlayStation Network must be signed in." with an OK button.

### Attempts, in the order of first appearance

| Order | Destination | Port | Times | Outcome | First seen (log line) |
|---|---|---|---|---|---|
| 1 | `collector.errors.ea.com` | 443 (from the game's own message, line 1278) | 9 | lookup refused | 915 |
| 2 | `1.1.1.1` (TCP) | 80 | 1 | connect denied | 1251 |
| 3 | `gcs.ea.com` | not determined | 1 | lookup refused | 1290 |
| 4 | `freeform-river.data.ea.com` | not determined | 4 | lookup refused | 1299 |

All later lines are repeats of 1 and 4. No `[HutNet]` line has `action=ALLOW`; no lookup
returned an address. `net-report.ps1 -AllowDenied`: exit 0 with 4 warnings.
`snapshot-game.ps1 -Compare`: unchanged (9949 files), during the run and again after.

### What each one is
- `1.1.1.1:80`: not the game. The emulator's own probe for the local IP address, made
  when the game asks for it (`sceNetCtlGetInfo`, next log line: "failed to retrieve").
  Confirmed from the emulator source and the log.
- The `errors` hosts: the game's error-reporting module (`EadpErrorsData`) sets up two
  base paths, `collector.errors.ea.com` and `a-collector.errors.ea.com`, both port 443.
  Only the first was looked up. Confirmed from the game's log messages.
- `freeform-river.data.ea.com`: listed as telemetry in R-002. Purpose from the name:
  likely, not confirmed.
- `gcs.ea.com`: purpose unknown.
- Five rounds of console HTTPS setup calls appear in the log, near several of these
  lookups, and the game loads its own certificate authorities in them (the emulator then
  skips certificate checks). That these hosts go through the console HTTP functions is
  likely; the log does not tie each lookup to a request.

### Sign-in and PSN calls
- `sceNpGetOnlineId` answered "signed out" (line 1301).
- The game made PSN WebApi commerce and entitlement requests (lines 1303 to 1343). They
  led to no `[HutNet]` line.

## Conclusion
- Nothing got past the guard: confirmed from the emulator log. Every attempt was refused
  before leaving the PC. The firewall rules were in place, and no attempt reached them.
- While signed out the game tries three EA host names, all for the first time during
  startup: confirmed. The redirector (`spring18.gosredirector.ea.com`) and the sign-in
  gateway hosts were not looked up.
- Selecting Hockey Ultimate Team showed the sign-in message and no new host name
  appeared in the whole run: confirmed. That the game decides this from the console's
  sign-in state alone is likely.
- The run did not crash: confirmed.

## Consequences
- U1: the next step is a signed-in state (T-027, T-028), as planned.
- The three hosts were expected "unknown" at login in R-002. They are attempted before
  sign-in. T-029 decides whether to redirect them or leave them failing; the game
  reached its menus with them failing.
- The `1.1.1.1` attempt will recur on every networked run, so a strict `net-report.ps1`
  will fail on it. Proposed, not made: with `hut_local_mode` on, the emulator answers
  the local address without probing.
- The firewall layer has not been seen blocking anything, because the guard acts first.

## Not done
- No timing: the log has no timestamps on emulator lines, so attempts are not tied to
  the moment Hockey Ultimate Team was selected.
- Ports of `gcs.ea.com` and `freeform-river.data.ea.com`.
- No Windows firewall log was examined.
