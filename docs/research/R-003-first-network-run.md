# R-003: First run with networking on, still signed out

Task: T-026. Date: not yet run. Time spent: preparation only (time box 1 session).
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

## Evidence
None yet.

## Conclusion
None yet.

## Consequences
None yet.

## Not done
The run itself.
