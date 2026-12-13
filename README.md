# OpenNHL24HUT

A local, single-player Hockey Ultimate Team for NHL 24 (PS4 build CUSA37933, app
version 01.60) running on Windows 11 in a private build of the nhl24pc emulator. The
game is made to believe it is online; every connection goes to a server on this PC
that stores the club. Nothing contacts EA, PSN or other players.

This repository contains no game files. You need your own copy of the game.

## Start here

```
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\init.ps1
```

checks the tools and runs every automated check.

| Read | For |
|---|---|
| `AGENTS.md` | Working rules, paths, commands (agents and humans) |
| `docs/milestones.md` | Owner guide: how milestones work and how to change the list |
| `docs/champions.md` | Owner guide: how to play Local Champions and change its numbers |
| `docs/requirements.md` | What the project must do |
| `docs/design.md`, `docs/decisions/` | How, and why |
| `docs/tasks.md`, `feature_list.json` | The plan and what passes today |
| `progress.md` | Session log |
| `docs/archive/` | Older log entries and the M1 and M2 plan details |
