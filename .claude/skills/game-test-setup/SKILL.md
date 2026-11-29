---
name: game-test-setup
description: One-time setup so agents can test the game without Windows permission prompts. Adds the project's two firewall rules (the owner clicks Yes once) and leaves them in place. Use before the first game-test run, or when game-test says the firewall block is not in place.
---

# Game test setup

All commands run from the repository root.

1. Look first:
   `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\status.ps1`
   - Both `OpenNHL24HUT-block` and `OpenNHL24HUT-block-in` listed as `applied`: nothing
     to do. Say so and stop.
2. If a game is running (`Get-Process nhl24`), stop here. Change nothing; ask the owner
   to quit it and run `scripts\stop.ps1`.
3. Tell the owner, before running anything: "Windows will ask for permission; choose
   Yes." You cannot click that prompt, and must not try to get around it.
4. Run, with a 10 minute timeout:
   `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\start.ps1`
5. Then stop the server and keep the rules:
   `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepFirewall`
6. Run `status.ps1` again. Expected: server stopped, both rules applied.

If the prompt was declined or missed, report that and stop. Do not retry on your own.

The rules block only the emulator from everything except this PC. They stay after a
reboot, until `scripts\stop.ps1` is run without the switch (one more prompt).
