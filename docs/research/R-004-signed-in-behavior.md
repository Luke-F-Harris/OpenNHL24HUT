# R-004: What the game does once signed in

Task: T-029. Date: 2026-11-28. Time spent: preparation only, of 2 sessions.
Unknowns addressed: U1.

## Question
With local identity on, does the game show a signed-in user, and what does it contact
next, in what order, on which ports?

## Method
Preparation (done):
- `config\hut.jsonc` maps the four redirector names of R-002 to 127.0.0.1
  (`emulator.redirects`) and the server listens on 42230 as well as the test port.
- `scripts\run-game.ps1 -Network -Identity` copies that table into the emulator
  settings, switches on `hut_local_identity` for the run, and fails the run if the log
  shows no sign-in.
- Emulator `hut-local` at `7077d55f`: local identity (T-027), placeholder authorization
  code (T-028), no outside probe for the local address (T-039).
- Not redirected: the three names the game tries while signed out (R-003). They keep
  failing, as the game reached its menus that way.

Each round:
1. Owner: `scripts\start.ps1`, then `scripts\run-game.ps1 -Network -Identity`; look for
   the user name `HUTPlayer` on the main menu, wait one minute, select Hockey Ultimate
   Team, note exactly what appears, back out, quit; `scripts\stop.ps1`.
2. Agent, on the log kept in `.local\logs\emulator` and the protocol log in
   `.local\logs\protocol`: `[HutNp]`, `[HutNet]`, `[Lib.Np` and `[Lib.Http]` lines;
   first bytes of each connection; `net-report.ps1 -AllowDenied`;
   `snapshot-game.ps1 -Compare`.
3. If a login-path name was refused, or a port was dialed with no listener, add it to
   `config\hut.jsonc` and run another round.

## Evidence
None yet: waiting for the first run.

## Conclusion
Not determined.

## Consequences
None yet.

## Not done
The runs.
