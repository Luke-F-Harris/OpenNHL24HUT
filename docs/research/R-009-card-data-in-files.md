# R-009: Card and player data in the local game files

Task: T-036. Date: 2026-11-29. Time spent: 1 of 3 sessions. **Not finished**: unpacking
the data needs an owner decision (see "Blocked on").
Unknowns addressed: U4.

## Question
Do the game files under `GAME\game\Data` and `GAME\game-UPDATE` contain a readable table
of players with positions and ratings, and HUT card definitions (U4)? In what container
and format?

## Method
Read only; nothing written under the game folder.
1. Identify the archive layout from folders, extensions and file headers.
2. Read public notes about existing readers and note their licenses.
3. Write our own reader under `.local\research\t036\` (Python 3.13, `python -I`):
   `toc.py` (index files and bundle records), `list.py` (every asset to `assets.tsv`),
   `scan.py` (byte search of every data file).
4. Unpack candidate assets and count player and card records.

## Evidence so far

### Container (confirmed from the files)
- Frostbite archives. `game\Data\Gen4b\` and the update layer
  `game-UPDATE\Patch\Gen4b\` hold index files (`.toc`, signed, header `00 d1 ce 01`,
  body at `0x22c`) and data files (`superbundlelayout\nhl_installpackage_0N\cas_NN.cas`;
  60 files, 40.8 GB).
- Index body: big-endian; asset bundle names Huffman-coded. A bundle's block gives, per
  entry, a location (update or base, install package, file number), offset and size.
- The first entry of a bundle is its record: a table of asset names and sizes, readable.
- `list.py` read all 149,902 bundles with no failure: 876,446 asset entries (676,262
  base, 200,184 update; by kind 613,491 `ebx` and 262,955 `res`).

### Compression (confirmed)
- Data blocks carry an 8-byte header with a compression code. In a random sample of 4,000
  assets, 3,999 began with code `0x11` (Oodle Kraken, by the public notes) and one was
  stored.
- Oodle is proprietary. No Python library for it is installed, and the project has no
  decompressor.
- A byte search of all data files found no uncompressed database: 77 hits of the
  database signature are chance matches in audio and picture data, and neither a known
  player name nor the expected database file name occurs.

### What the names show (names only; contents not read)

| Names | Count | Suggests |
|---|---|---|
| `ui/textures/common/playerportraits/p<number>` | 13,713 | player pictures by art number |
| `ui/textures/common/ultimateteam/yoy/24/cards/players/...` | 1,286 asset names | HUT player card artwork |
| `.../cards/` other folders (arenas, coach, jerseys, logos, collectibles, ...) | | artwork for other card kinds |
| `globals/chunkfilecollector*` | 9 | lists of loose files, where public notes place the databases |

No asset is named like a roster database or a HUT card table.

### Public notes and readers
| Project | License | Use to us |
|---|---|---|
| SonkuModz/HockeyModdingSuite | none found | describes NHL 24: roster database `gamemodes/database/t3db/nhl_game.db` (EA "t3db" tables; player names, positions, ratings), needs an Oodle library. Ideas only (ADR-0008). **Unverified by us** |
| Kalmarv/frostbite-formats | GPL-3.0 | other games' readers |
| FrostyToolsuite | GPL-3.0 | modding platform |
| FMTDev/FMT.Releases | none found | releases only |
| puckhead73/nhl-modding-studio | none found (MIT intended) | covers NHL 07 to 21 |
| ooz and ports | GPL (per search results; not read) | open-source Oodle decompressor |

Sources: the repositories on github.com under those names, read 2026-11-29.

## Blocked on
Opening any asset needs an Oodle decompressor. Options put to the owner:

| Option | Needs | Notes |
|---|---|---|
| A. Official Oodle library (`oo2core_*_win64.dll`) from software the owner already has | the owner's file or permission to look for it | simplest; proprietary, stays outside the repository |
| B. The decompressor inside the game's own program, loaded by our tool from the owner's copy | nothing new | no download; extra work and uncertain; runs game code outside the emulator |
| C. Open-source decompressor (GPL) as a separate local program | download and build, owner approval | license must be checked first; kept out of the repository |

## Conclusion
Not determined yet. The container and its index are readable with our own code; whether
player ratings and HUT card definitions are present is unknown until assets can be
unpacked.

## Not done
- Unpacking, the roster database, record counts, HUT card tables, extraction
  recommendation and effort.
