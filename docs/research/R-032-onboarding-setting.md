# R-032: The onboarding setting around a HUT CPU match

Task: T-088. Date: 2026-12-03. Time spent: 1 of 2 sessions.
Unknowns addressed: U2 (also U9).

## Question
Does the game ask for `ONBOARDING_SETTINGS_ENABLED_HUT` for a HUT CPU match, and what
happens when it is missing (R-020 "Consequences")? What would it need?

## Method
Static reading only: the 1.60 binary (read only) and the screen files unpacked in T-070
(read only), with the readers of T-020, T-035 and T-067 (`disasm.py`, `func.py`, `ps4elf.py`),
LLVM `llvm-objdump` (Visual Studio 2022 Build Tools) and Python 3.13 with `python -I`. New
helpers in `.local\research\t088\`: `view.py` and `sh.py` (compact lines of a disassembly),
`xr.py` (code and data that refer to an address), `tab.py` (a table of text pointers),
`w.py` (instructions that use a field offset), `cf.py` (whether every path of a function
passes an address).

No game run. The three places that ask (below) are all in or after a HUT match, and no HUT
match can be reached yet (R-036 section 4: the game group). The name is looked up inside
the game, in the `preAuth` reply it already holds, so no server or emulator log can show
the lookup. A run could add nothing.

Addresses are the binary's own (load base 0). **Confirmed (code)**: read in program code, a
service description or a screen script. **Likely**: follows from these; a deciding step
was not read to the end or not run. **Unknown**.

Terms: a **job** is a small program inside the game that runs a list of **steps** and then
its follow-up code. A **screen service** is a script that asks jobs for the data of a
screen. **GameEnter** is the program's own notice that gameplay is being entered.

## Evidence

### 1. The name and the job that reads it
| Fact | Where | Confidence |
|---|---|---|
| The name's text is `0x9388f4b`, held in pointer `0xa608390`; the only code that takes that pointer is `0x3c8f89d` | binary | confirmed (code) |
| It belongs to the job `nhl-job:online-user:settings:onboarding:state:get` (input `GameType`, output `IsEnabled`); entry `0x3c8f390`, choice of the name `0x3c8f720` | binary; the service description `job__online_user__settings` | confirmed (code) |
| `GameType` `HUT` or `HUT_COMPETITIVE_SEASONS` selects the name (`0x3c8f89d` to `0x3c8f8bf`) | binary | confirmed (code) |
| The lookup is a step `ENABLED` on the data service `nhl-data:online-config:info:get` (`0x3c8ff88`) | binary | confirmed (code) |
| That service (`0x3596990`): not connected, success with empty text; connected and the name found, its text; connected and **not found**, an error "Lookup failed" (`0x3596c8c`) | binary; R-020 way D | confirmed (code) |
| `IsEnabled` is true only when the text is exactly `1` (`0x3c905f5`, text at `0x95d41ae`); anything else, including empty, is false | binary | confirmed (code) |

### 2. When it is asked in a HUT CPU match
| # | Place | When | Confidence |
|---|---|---|---|
| A | **Gameplay setup**, program code. The GameEnter notice (test at `0x251be04`) calls `0x256e6d0` (`0x251c097`), which is also what the view `nhl:system:gameplay:setup` runs (registered at `0x25bf3db`). Its main part `0x259dbd0` adds the job with `GameType` `HUT` (`0x259fc29`, `0x259ff4d`) when the game mode (field `+0x7f0`) is 14 `ULTIMATE_TEAM` or 20 `HUT_RUSH` (switch `0x259fc0f`; mode names in the table `0xa5b3e80`, the field is set at `0x25aab26`). Every path of `0x259dbd0` passes that switch. Online and offline are not told apart here | at the start of a HUT match, while gameplay is entered | code confirmed; that a HUT CPU match raises GameEnter in mode 14 likely |
| B | **Pause menu, end of game, HUT post-game hub**: the hub menu screen service (`hubmenuservice.lua`). It asks when `isOnlineMode` is true and the game was not disconnected. `hubmenumap.lua` gives `HUT` for Squad Battles and Rivals. `hutgamesetup.nav`, state `HutGameplay`, sets `isOnlineMode` true for the HUT setup flow, also when the opponent is the CPU. `pause.nav`, `endofgame.nav` and `hutpostgamehub.nav` load the service with that value; `abortgame.nav` passes none, so nothing is asked there | when the player pauses; when the game ends | scripts confirmed; that a started CPU match goes through `HutGameplay` likely |
| C | **Match settings on the setup screen** (`gamesettingsservice.lua`, opened from `coop\gamesetup.nav`). On the player's own side the screen gets play mode `HUT_GAME_SETUP` and asks. On the CPU side it gets `HUT_COMMON_GAME_SETUP_CPU`, which the script excludes (`basegamesetup.lua` chooses the side) | only if the player opens "edit team and settings" on his own side | confirmed (scripts) |

Nothing before the game group asks: the tiles, opponent choice, difficulty, period length
and "edit lineup" screens use none of the three places. This agrees with R-036. One
correction to R-036 section 8: its logs cannot show this, since the lookup sends nothing;
the config sections listed there are a different mechanism (`fetchClientConfig`).

### 3. What the value changes
| Value | At A | At B and C | Confidence |
|---|---|---|---|
| `1` (`IsEnabled` true) | the follow-up `0x25a0160` sets the match's general default settings with setting context 96 in place of 58 (`0x25a131a`, `0x25a2ae8`; the same again at `0x25a19cd`, `0x25a1b47`) | the visual helpers button is in the settings menus | code confirmed; what differs between the two contexts unknown |
| any other text, e.g. `0` | context 58, the ordinary one on those paths | the button (`visual_helper_button`) is taken out (`gamesettings.lua`; `gamesettingsoffline.lua` for the in-game menu) | confirmed (code, scripts) |

### 4. What happens when it is missing (our server today)
| Place | Effect | Confidence |
|---|---|---|
| All | the data service answers "Lookup failed", so the job fails. How a job with a failed step goes on: the "then" function `0x78153a0` keeps the follow-up at `+0x28` and the caller's reply slot (`OriginalResponse`) at `+0x38`; the end of the job (`0x7815dc0`, from `0x781624c`) answers that slot with the error and **does not run the follow-up** when a slot is set and a step failed. The onboarding job passes its caller's slot on (`0x7830a30`, `0x3c90242`), so its value code `0x3c904d0` is skipped and the caller gets an error | likely (read in code, not run) |
| A | the onboarding job is the last step of the gameplay setup job, which hands over the GameEnter reply slot (`0x259ff9c` to `0x25a002f`). So **the follow-up `0x25a0160` is skipped**: it is the part that sets the match's general default settings and what follows them. What the match then does (does not load, crashes, or plays with other settings) is not known | skipping likely; effect unknown |
| B | the hub menu service passes every failed request but one (`objectivesInfo`) to the game's error handler (`_HandleDataSourceFailure`). Likely an error popup in the pause menu and after the game. Its own default for the helpers stays "available" | script confirmed; popup likely, its text unknown |
| C | the failure is ignored on purpose (`_HandleDataSourceFailure` calls the success handler); the helpers button stays | confirmed (script) |

R-020 gave "unknown" for what the jobs do after the error, and named only online games and
"game set-up code". The set-up code is A, and it also covers HUT matches against the CPU.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Is the name asked for a HUT CPU match? | **Yes**: at gameplay setup when the match starts, again from the pause menu and the end-of-game and post-game screens, and from the setup screen's own-side match settings if opened. Not before the game group | A: likely. B: likely. C: confirmed (scripts) |
| What if it is missing? | An error, not a quiet "off". At A the rest of the match's settings set-up is likely skipped; at B likely an error popup; at C nothing is seen | as in section 4 |
| What does it need? | The pair `ONBOARDING_SETTINGS_ENABLED_HUT` in the `preAuth` reply's configuration (`blaze.pre_auth.config`). No new message and no emulator change | confirmed (code) for the source; not run |
| Value | `0` or `1` both give success. `0` keeps the ordinary setting context and hides the visual helpers button; `1` shows it and switches the context. EA's value is unknown | confirmed (code) |

## Consequences
- `docs\protocol.md` updated. No design or ADR change.
- Proposed (not added; the owner decides):

| # | Task | Content | Size |
|---|---|---|---|
| 1 | build | Send `ONBOARDING_SETTINGS_ENABLED_HUT` in the configuration: the default in `HutConfig`, `config\hut.jsonc` with a comment citing this finding, `UtilHandlerTests`. Proposed value `0`. It must be in before the first HUT match reaches gameplay (before or inside R-036's tasks 5 and 6). Nothing can be seen in the game until then | small, 15 to 40 lines |
| 2 | check, inside R-036's tasks 6 and 7 | With a started match: gameplay loads with its settings; pause menu and post-game screens show no popup; the helpers button is absent with `0` | no extra task |

- For the owner: the value. `0` (proposed) means no visual helpers button in HUT match
  settings. `1` offers it, but what the other setting context changes in the match is
  unknown.
- The club game types also read `ONBOARDING_SETTINGS_MAX_DIV_EASHL`; they are not HUT and
  nothing is proposed for the other 21 names.

## Not done
- No run; nothing here was watched in the game.
- Not established: the effect of the skipped follow-up at A; the meaning of setting
  contexts 58 and 96; which conditions inside `0x25a0160` lead to each of its two reading
  places; that GameEnter carries a reply slot in the running game; the popup at B.
- The job framework was read only as far as the question needs (the end of a job with a
  failed step), not its other modes.
- Screen files: only those unpacked in T-070 were searched.
- No text in game files or screen scripts asked for any action. (A comment in
  `gamesettingsservice.lua` about ignoring errors was read as data.)
