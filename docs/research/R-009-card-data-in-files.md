# R-009: Card and player data in the local game files

Task: T-036. Date: 2026-11-29. Time spent: 1 of 3 sessions.
Unknowns addressed: U4.

## Question
Do the game files under `GAME\game\Data` and `GAME\game-UPDATE` contain a readable table
of players with positions and ratings, and HUT card definitions (U4)? In what container
and format?

## Method
Read only; nothing written under the game folder (`snapshot-game.ps1 -Compare` exit 0).
1. Identify the archive layout from folders, extensions and file headers.
2. Read public notes about existing readers and note their licenses.
3. Write our own readers under `.local\research\t036\` (Python 3.13 standard library).
4. Unpack the candidate files and count players and card records.

### Commands
From `.local\research\t036\`; output stays there, untracked. The whole sequence takes
under a minute and about 1 GB.

| Step | Command | Output |
|---|---|---|
| List every asset | `python -I list.py` | `assets.tsv` |
| Unpack the loose files | `python -I get.py` | `out\` (3,225 files) |
| Player counts and checks | `python -I stats.py` | |
| Card-identifier search in loose files | `python -I stats2.py` | |
| Raw byte search of the data files | `scan.py` | |

Modules: `toc.py` (index files, bundles, chunks), `cas.py` (unpacking), `files.py`
(loose-file list), `t3db.py` (databases).

### Unpacking library
The data is Oodle-compressed. With the owner's agreement, the PC was searched for an
Oodle library; `cas.py` loads `oo2core_9_win64.dll` from the owner's Steam install of
EA SPORTS FC 27, where it is: not copied, not committed. It is signed by Electronic Arts
(signature valid), SHA-256 `4f03d6b26a269e1306929a966d21f56193570e4a9d528bc2974ce5abc6c21bd7`.
Environment variable `OODLE` selects another copy.

## Evidence

### Container (confirmed)
- Frostbite archives: `game\Data\Gen4b\` plus the update layer
  `game-UPDATE\Patch\Gen4b\`. Index files (`.toc`) and data files
  (`superbundlelayout\nhl_installpackage_0N\cas_NN.cas`; 60 files, 40.8 GB).
- Index file: starts `00 d1 ce 01`, body at `0x22c`, big-endian. Header words give the
  offsets and counts of a bundle table (16 bytes: name, size, offset) and a chunk table
  (20 bytes: identifier stored byte-reversed, then the position of a 12-byte entry:
  location, offset, size). Bundle names are Huffman-coded.
- A location is four bytes: unused, update-or-base, install package, file number.
- A bundle block lists (offset, size) pairs; a flag byte per pair says whether a new
  location precedes it. The first pair is the bundle record: a table of asset names and
  sizes (little-endian), then data in the same order.
- Packed data is a run of blocks with an 8-byte header (raw size, compression code,
  packed size). 3,999 of 4,000 sampled assets began with code `0x11` (Oodle); 3,000
  other sampled assets unpacked, the ordinary ones to their listed sizes.
- `list.py` read all 149,902 bundles with no failure: 876,446 asset entries.

### Loose files and databases (confirmed)
- The asset `globals/chunkfilecollector` names one chunk: a list of loose files with
  56-byte entries (name, packed range, position, size, chunk identifier). Files sharing
  a chunk are found by the packed range of their 256 KiB blocks.
- All 3,225 listed files unpacked at their listed sizes, among them 13 `.db` files:
  `gamemodes/database/t3db/nhl_game.db` (13,726,652 bytes, 119 tables), four roster
  variants under `gamemodes/roster/` and eight language files under `loc/`.
- Database format (little-endian): `DB 00 08`, file size at `+8`, table count at `+16`,
  directory of (short name, offset) from `+24`. Table header: record size `+8`, string
  area size `+16`, capacity `+20`, records written `+22`, field count `+28`; 16-byte
  field descriptions from `+40` (type, bit position, short name, bit width). Integers
  are bit fields stored from the lowest bit, offset by a minimum; text is fixed-width or
  Huffman-coded. A set top bit in a record's last byte marks it deleted.
- A companion XML file (`-meta.xml`) in the game gives full table and field names and
  minimums.
- Check: for the player tables read, the computed table length equals the distance to
  the next table.

### Players (confirmed, `nhl_game.db`)

| Table | Records | Holds |
|---|---|---|
| `exhibitionplayerbiotable` | 9,067 | identity: name, positions, team, picture number, size, birth and career data (89 fields) |
| `exhibitionskaterai` | 8,109 | skater ratings (103 fields) |
| `exhibitiongoalieai` | 958 | goalie ratings (50 fields) |
| `exhibitionteams` | 531 | teams: names, abbreviations, league, colors (188 fields) |
| `exhibitionrostertable`, `exhibitionplayers` | 11,038 and 12,183 | team lineups |

- Every identity record has exactly one rating record, joined on `game_id` (5 to 56817).
- Overall rating is `skill_overall`; attributes are the `c_...` fields (`c_overall` is
  not the overall rating).
- Position `positionprimary`: 0 C (2,247), 1 LW (1,691), 2 RW (1,324), 3 LD (1,805),
  4 RD (1,042), 5 G (958). Checked against well-known players, whose positions matched
  and whose overall ratings are in the 90s.
- League 0 has 36 team entries: the 32 NHL clubs and 4 all-star teams.
- 7,226 of 9,062 distinct picture numbers have a portrait asset
  (`ui/textures/common/playerportraits/p<number>`).
- Roster variants: `initial_experience.db` 9,000 players, `entry_draft.db` 9,102,
  `threes_campaign.db` 9,108. Which one a given mode loads: unknown.

### HUT card definitions (not found)
- None of the 119 tables, nor of the other databases' tables, is a card, pack, rarity or
  price table.
- Of the loose files that mention card fields, the largest are descriptions of the
  screens' data (`gamemodes/service-defs/`), and sample answers for screens
  (`gamemodes/service-stubs/`) holding made-up example cards. Neither is a catalog. One
  sample card's identifier (6029) is not a roster `game_id` of that player.
- Artwork for HUT cards is present (`ui/textures/common/ultimateteam/...`; for example
  1,286 asset names under `cards/players/`).
- Likely: card definitions, prices, packs and odds came only from EA's server. Not
  proven: the insides of the 876,446 assets were not searched.

### Public readers considered (none used as code)

| Project | License | Use |
|---|---|---|
| SonkuModz/HockeyModdingSuite | none found | NHL 24 format notes, read as ideas only (ADR-0008) |
| Kalmarv/frostbite-formats | GPL-3.0 | not used |
| FrostyToolsuite/FrostyToolsuite | GPL-3.0 | not used |
| FMTDev/FMT.Releases | none found | not used |
| puckhead73/nhl-modding-studio | none found (MIT intended) | does not cover NHL 24 |
| ooz and ports | GPL (per search results) | not used |
| Oodle library | proprietary | the owner's own copy, loaded in place |

## Conclusion
- **Base rosters: yes** (confirmed). Names, positions, teams, overall and attribute
  ratings for 9,067 players, in EA "t3db" databases inside the game's Frostbite archives,
  readable with our own code plus an Oodle library.
- **HUT card definitions: not found**; likely server-only. The design section 3.9
  fallback applies: build cards from the base roster, with rarity, prices and packs
  defined by us.
- Team logos: artwork present; how the game's logo numbers map to teams was not checked.

### Recommended extraction method
`hut-extract` in C#, ported from these readers: index files, bundle records for the one
collector asset, the chunk table, the loose-file list, then the database tables, into
`.local\catalog\catalog.db`.
- Oodle: call the library from a path in `config\hut.jsonc`; stop with a clear message if
  it is missing. Tests use small made-up files and a stand-in unpacker, so they need no
  game files or library.
- Effort: estimated five tasks of about 100 lines (archive index; chunks and loose
  files; unpacking; database reader; catalog output), two to three sessions.

## Consequences
- U4 resolved for players; card economy values are ours to define.
- Setup gains a requirement: an Oodle library the owner already has. For a PC without
  one, the unpacker inside the game's program would need its own spike. Owner decides
  whether that matters.
- Proposed for `docs/design.md` 3.9 (not made): mark the container and roster data [C],
  card definitions "not found", name the extraction method and the Oodle requirement.
  `docs/protocol.md` unchanged (no message learned).
- M4: decide which roster database to extract, and rarity rules.
- Lead for T-070 and the M3 to M5 tasks: `gamemodes/service-defs/` (`job/ut`, `view/ut`:
  including `rivals`, `squad_battles`, `opponentsquad`, `match`) describes the data
  passed between screens and game, and `service-stubs/nhl_ut_rivals_...` holds sample
  Rivals screen states. These are the screen definitions R-008 had not read.
- T-035's open point, which opponent field gives the squad ID, may be answered there.

## Not done
- Contents of assets other than the loose files; other file collectors' lists (screen
  artwork) were not read.
- Logo and jersey number mapping; the meaning of most rating and bio fields.
- How `cardDbId` in messages relates to players (needs the game running, or the screen
  definitions).
