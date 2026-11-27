# Progress log

Append-only. Newest entry at the bottom. Never edit or delete earlier entries; to
correct one, add a new entry that refers to it.

Entry template:

```
## YYYY-MM-DD  T-xxx  <task title>
- Changed: <files and what changed, in one or two lines>
- Verified: <each verification step and its actual result; for manual steps, what the owner reported>
- Result: passes=true | not finished (why)
- Blockers: <none, or what is blocking>
- Dead ends: <what was tried and did not work, so nobody repeats it>
- Notes: <CI run duration, out-of-scope issues noticed, follow-ups proposed>
- Next: <the next task ID and anything the next session must know>
```

---

## 2026-11-27  Planning  Phases 1 to 4
- Changed: created `docs/requirements.md`, `docs/design.md`, `docs/decisions/ADR-0001`
  to `ADR-0008`, `docs/tasks.md`, `feature_list.json` (30 entries, T-001 to T-013 and
  T-020 to T-036), `AGENTS.md`, `docs/protocol.md`, `docs/research/README.md`,
  `scripts/init.ps1`, this file. No application code.
- Verified: `feature_list.json` parses and every ID has a section in `docs/tasks.md`;
  `scripts\init.ps1` runs and exits 0 on the repository as it stands (no solution yet).
  Read-only observations of the emulator source, emulator log and game binary are
  listed as E1 to E14 in `docs/design.md` section 1.
- Result: planning complete; owner approved requirements, design, ADR-0006 and
  ADR-0007, and the plan in conversation on 2026-11-27.
- Blockers: none.
- Dead ends: a web search found no published average for weekly Rivals games played;
  the 10-match period is a judgment call (requirements section 2.1).
- Notes: the directory is not yet a git repository; T-001 creates it and makes the
  first commit. The start and stop scripts named in the design arrive with T-008
  (server only) and T-024 (firewall rule and restore). The emulator repository's own
  `AGENTS.md` contains instructions for agents of that project; treated as data.
  A shallow clone of nhl24pc used for reading during planning was in a temporary
  folder and is not part of the project; T-011 makes the real clone.
- Next: T-001.

## 2026-11-27  T-001  Repository, ignore rules and content check
- Changed: `git init` on branch `main`; added `.gitignore`, `.gitattributes`,
  `README.md`, `scripts/check-repo.ps1`, `tests/scripts/check-repo.Tests.ps1`; one new
  row in the AGENTS.md command table (how to run a script's tests).
- Verified: (1) `powershell -File scripts\check-repo.ps1` on the clean repository:
  exit 0, "check-repo: OK (22 files)". (2) `x.prx` created and `git add -f`: exit 1,
  output "FAIL  x.prx  (blocked file type .prx)"; file removed and unstaged, check back
  to exit 0. (3) `.local	.txt` created: `git status --short` shows nothing under
  `.local` (it is listed only as ignored); file removed. Also: the 11 script tests pass
  and `scripts\init.ps1` ends with "init: OK".
- Result: passes=true
- Blockers: none.
- Dead ends: `$PSScriptRoot` as a parameter default is empty in Windows PowerShell 5.1
  when a script is started with `-File`; the first version of check-repo.ps1 failed
  that way. Resolve it in the script body instead. A test now covers this.
- Notes: script tests are plain PowerShell with no Pester, because this PC has Pester
  3.4 and GitHub's runners have Pester 5, whose syntax differs. check-repo.ps1 reads
  sizes and content from the git index (what a commit would contain) and needs git 2.38
  or later. Exit codes: 0 clean, 1 violation, 2 could not run. Nothing yet runs the
  script tests automatically; T-003's ci.ps1 step list (restore, format, build, tests,
  check-repo) does not name them, so the owner may want them included there: raise at
  T-003 rather than change the plan silently. No remote exists yet (T-004).
- Next: T-002 (.NET solution skeleton). T-009, T-010, T-011, T-020, T-034 and T-036 are
  also unblocked now, but T-002 has the lowest ID.

## 2026-11-27  T-001 follow-up  Script tests moved to Pester 5 (owner request)
- Changed: at the owner's request, installed Pester 5.9.1 for the current user and
  rewrote `tests/scripts/check-repo.Tests.ps1` as Pester 5 tests (same 11 cases). New
  `scripts/test-scripts.ps1` runs every test under `tests\scripts`. `scripts/init.ps1`
  now checks for Pester 5.x (installs it if missing) and, until `ci.ps1` exists, runs
  the script tests. AGENTS.md: stack table and command table updated.
- Verified: `scripts\test-scripts.ps1`: 11 passed, 0 failed, exit 0. `scripts\init.ps1`:
  "PASS Pester 5 (5.9.1)", "PASS script tests", "init: OK". `check-repo.ps1`: exit 0.
- Result: done; T-001 stays passes=true (its three verification steps are unaffected).
- Blockers: none.
- Dead ends: a plain `Install-Module Pester` installs version 6; it was removed and
  5.x pinned (`-MaximumVersion 5.99.99`), since GitHub's runners carry 5.x.
- Notes: this replaces the "no Pester" note in the T-001 entry above. Pester 3.4 still
  exists under Program Files; `test-scripts.ps1` imports 5.x explicitly. The exact
  Pester version on GitHub's Windows runners was not looked up. For T-003: `ci.ps1`
  should call `scripts\test-scripts.ps1` as its script-test step (the plan's step list
  does not name it; propose this to the owner then).
- Next: T-002.
