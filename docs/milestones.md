# Milestones: owner guide

Milestones are long-term goals that count your matches and pay a reward once. The list is
our own (NHL 24's real list is not known), and every number in it can be changed.

## Where you see them

In Hockey Ultimate Team, open **Objectives**, then the **Milestones** tab. Each group has a
line at the top ("Finish every Career milestone") showing how many are done, then one line
per milestone with its reward, its progress bar and, when the goal is reached, **Collect**.

The **Objectives tab after a match does not list milestones**. It only shows "Complete
objectives to earn extra rewards!". The match is still counted. This is an accepted
limitation: the game does not ask our server for the list that tab draws, and changing that
would mean patching the game.

## What counts

A match counts once, when the server records its result (Squad Battles and Rivals).
A match you quit without a result does not count, and matches played before milestones
existed are not added afterwards.

| Event name in the settings | Adds |
|---|---|
| `games_played` | 1 for every recorded match |
| `wins` | 1 for every win |
| `overtime_wins` | 1 for every win in overtime or a shootout |
| `goals` | the goals your team scored |
| `assists` | your players' assists (Rivals only; Squad Battles does not report them) |
| `shutouts` | 1 for every win with no goal against |

## Collecting

Press Collect on a finished line. The coins are added at once. Packs arrive unopened; open
them from the Store. Each milestone pays once.

## Changing the list

1. Stop the server: `powershell -File scripts\stop-server.ps1`.
2. Edit the section `milestones` in `config\hut.jsonc`. The comment above it gives the
   limits of every field.
3. Start as usual. A mistake in the section stops the server at start with a message that
   names the milestone.

One milestone looks like this:

```
{ "id": 109, "description": "Score 200 goals", "event": "goals", "goal": 200, "coins": 3000, "packs": [13] }
```

- `id` is how the saved progress finds its milestone. Give a new one a number never used
  before, and never reuse the number of a removed one.
- `mode` (optional) counts one mode only: 72 Squad Battles, 73 Rivals.
- Give `coins`, `packs` or both. Pack numbers are those of `packs.definitions`.
- `reward_text` (optional) replaces the reward text made from the coins and pack names.
- A new milestone starts at 0.
- A changed goal applies at once: lower it below your count and it becomes collectable.
  A collected milestone stays collected.
- A removed milestone disappears from the screen.
- A new group needs its own `id` and `name`, and `category` 1. Categories 4 and 5 are
  further tabs of the game, not yet seen on screen with our data.

## Checking and resetting

- `dotnet run --project src\Hut.Admin -- club` lists every milestone with its count and state.
- `dotnet run --project src\Hut.Admin -- reset-milestones`, with the server stopped, sets
  all progress back to nothing after you type `reset`. A copy of `club.db` is kept in
  `.local\data\backups\` first (put it back with `... -- restore <file>`). Coins and packs
  already paid stay, so a collected milestone can then be earned and paid again.

## Not tried in the game

"Collect all", a group with every milestone collected, and the milestone tabs of
categories 4 and 5. After collecting everything available, the Objectives box on the hub
showed empty bars; why is not known.
