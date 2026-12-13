# Local Champions: owner guide

Local Champions is a short run of matches against the computer, with one reward at the end.
The rules and numbers are our own (ADR-0012), not NHL 24's, and can be changed.

## How to try it

1. Play as usual (`scripts\play.ps1` or the desktop shortcut) and open Hockey Ultimate Team.
2. Win Squad Battles matches until you have 3. Wins you already have count.
3. On the **Online** tab, open the **Local Champions** tile. It shows "Qualified".
4. Press **Play game**, check your lineup, press Options, then **Ready team**.
5. Play your 5 matches. They can be spread over as many sessions as you like.

A match you quit counts as a loss of the run. After quitting, the game says "Lost connection";
press OK, and it goes to the main menu. Open Hockey Ultimate Team again to carry on.

**More info** on the Champions screen shows where you stand and what each number of wins pays.

## Rewards

Paid once, after the last match, by the number of wins. Each match also pays the normal
match coins. Packs arrive unopened, under **Store**, **Unopened Packs**. The Champions screen keeps
showing your old coin total until you go back to the HUT menu.

| Wins of 5 | Coins | Packs |
|---|---|---|
| 0 | 500 | none |
| 1 | 750 | Basic |
| 2 | 1,000 | Basic |
| 3 | 2,000 | Silver |
| 4 | 4,000 | Gold |
| 5 | 6,000 | Gold and a player pick |

After the last match the screen says "Not qualified": the run is over and paid, and **More info**
shows what it paid. New Squad Battles wins count towards the next run.

The game's own "Reward summary" page stays empty; our table is on **More info**.

## See your run on this PC

```
dotnet run --project src\Hut.Admin -- club
```

The lines starting with `Champions:` show the open run (or how many qualifying wins you have)
and every ended run with its record and what it paid.

## Changing the numbers

Section `champions` of `config\hut.jsonc`; each value is explained there. Restart the server
(stop and start the game) after a change.

| Setting | Meaning |
|---|---|
| `qualify_wins` | Squad Battles wins that open a run |
| `run_matches` | matches in a run |
| `rewards` | one entry for each number of wins from 0 to `run_matches`, so both change together |
| `cpu_difficulty` | 0 Rookie to 4 Superstar |
| `match.period_length` | minutes per period |

A new run length or reward table applies from the next run; an open run keeps its own.

## Known limits

- The countdown on the Champions screen shows zeros and its title is hard to read. There is no
  time limit.
- "Reward summary" is empty, and the "Seasons progress" tab after a match is empty.
- Only the period length and the difficulty of `champions.match` reach the game. Icing, offsides
  and penalties stay as the game sets them.
- A crash during a match counts as a loss, as a quit does.
- Not yet seen in the game: a Champions match that was won.
