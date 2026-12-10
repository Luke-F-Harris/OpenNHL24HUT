# R-051: Rivals, the create-game route

Task: T-144. Date: 2026-12-09. Work in progress: this note is replaced by the full finding
when the task ends.

## So far
- The matchmaking object keeps a state. "Create game" sets it to waiting; the create-game
  reply moves it to "created, waiting for ready-for-setup"; only a second event
  ("ready for game setup", from the game's own network layer) returns it to idle. That second
  event never came in the runs so far (read-only hooks and disassembly: binary `0x3bb1b80`,
  `0x3baf070`, `0x3baf300`).
- Answering 4/3 (advance game state) with success, making the new game a real game
  (`GGTY` 0) and adding `NHL_RosterCRC` and `NHL_TunerCRC` did not bring that event.
- With a peer-to-peer topology (`NTOP` 130) the game once tried a UDP broadcast to
  255.255.255.255 port 9999. The guard refused it; nothing left the PC. Do not send `NTOP` 130.
