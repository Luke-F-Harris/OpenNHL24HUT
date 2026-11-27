# ADR-0007: Emulator: our own GitHub copy of nhl24pc, pinned at v0.9.5, built in a separate folder

Status: Accepted by the owner 2026-11-27 (private copy confirmed; no public fork).
Traces to: REQ-100, 112, 142. Unknown: U10.

(The file name keeps its original slug; the first draft proposed a patch series.)

## Context

We need our own build of nhl24pc (GPL-2.0-or-later) with a few changes. The installed
0.9.2b folder must stay untouched. Agents in later sessions must be able to rebuild
the exact emulator. The owner asked for a GitHub fork rather than a patch series, and
wants the project kept private.

A fork made with GitHub's Fork button from a public repository is always public;
GitHub does not allow a private fork of a public repository.

## Options considered

1. **Private copy on GitHub ("mirror").** Create a private repository under the
   owner's account, push upstream's history to it, keep upstream as a second remote.
   Works exactly like a fork for branching and rebasing, but is private and has no
   "forked from" link.
2. **Public GitHub fork.** One click, shows the upstream link, but our sign-in and
   redirection changes would be publicly visible, which goes against "no public
   distribution".
3. **Patch series in the main repository** (first draft). No second repository, but
   clumsier to work with. Rejected by the owner.

## Decision

Option 1 (confirmed by the owner).

- Repository: `Luke-F-Harris/nhl24pc-hut` (private), cloned to
  `C:\code\OpenNHL24HUT-emu`. Remote `origin` is the private copy; remote `upstream`
  is `HajDEO/nhl24pc`.
- Branch `hut-local` starts at upstream tag `v0.9.5`
  (commit `035d65c9d0eed56275c8775a105df61298aa1835`) and carries our commits.
- The main repository records the exact emulator commit to build in
  `emulator\PIN` (repository URL and commit hash). `scripts\build-emulator.ps1` checks
  out that commit, so a session can always rebuild the same emulator. Moving the pin
  is a normal reviewed change.
- GitHub Actions is disabled on the emulator repository: upstream's build workflow is
  heavy and would consume the free minutes.
- All emulator code stays GPL-2.0-or-later. Because the copy is private and not
  distributed, no further obligation arises; if it is ever shared, the source goes
  with it.
- Build output and its `user\` folder go to `.local\emu\` in the main repository. The
  emulator is started with `-g <installed game>\game\eboot.bin -p nhl24.xml`; it uses
  the `user\` folder beside its own executable (confirmed in the emulator source), so
  the installed copy's `user\` is never touched.

First task after building: confirm v0.9.5 plays a full offline match as 0.9.2b does
(U10). If not, the branch is restarted from the commit matching 0.9.2b and this ADR is
amended.

## Consequences

- Two repositories to keep in step; `emulator\PIN` is the link, and the CI script
  checks that the pinned commit exists on `origin`.
- Updating to a newer upstream release means rebasing `hut-local` onto the new tag.
- Building needs Visual Studio 2022 C++ build tools with Clang, CMake and Ninja
  (several GB). The owner has approved installing them; `scripts\install-emu-tools.ps1`
  does it with winget.
- The upstream project's rules for contributors (no game-specific changes, no tests)
  apply to contributions sent upstream. We send nothing upstream; we do follow its
  code style so rebases stay easy.
