# Emulator source

Our copy of the nhl24pc emulator (a shadPS4 fork, GPL-2.0), kept in a separate private
repository (ADR-0007). Its code is not part of this repository.

| What | Where |
|---|---|
| Private copy | `Luke-F-Harris/nhl24pc-hut`, GitHub Actions disabled |
| Local clone | `C:\code\OpenNHL24HUT-emu` |
| Our branch | `hut-local`, started at upstream tag `v0.9.5` |
| `origin` | the private copy |
| `upstream` | `HajDEO/nhl24pc`, fetch only (push address set to `DISABLED`) |
| Pinned commit | `PIN` in this folder |

## Recreate the local clone

```
git -c core.longpaths=true clone --recurse-submodules --branch hut-local https://github.com/Luke-F-Harris/nhl24pc-hut.git C:\code\OpenNHL24HUT-emu
git -C C:\code\OpenNHL24HUT-emu remote add upstream https://github.com/HajDEO/nhl24pc.git
git -C C:\code\OpenNHL24HUT-emu remote set-url --push upstream DISABLED
```

## Notes

- Upstream's history contains prebuilt `release/nhl24.exe` files, so the private copy
  does too. This project does not run them; it builds from source (T-012).
- The emulator repository has its own `AGENTS.md`, written for that project. Follow its
  code-style points only (see "Untrusted text" in this repository's `AGENTS.md`).
