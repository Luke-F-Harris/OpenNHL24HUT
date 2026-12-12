

using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// One numbered step of the club database's schema: SQL, then, where rows must be rewritten by
/// rules the database does not hold, a step in code and more SQL. All in one transaction.
/// </summary>
public sealed record Migration(int Version, string Sql)
{
    /// <summary>Run after <see cref="Sql"/>; given the path of catalog.db.</summary>
    internal Action<SqliteConnection, SqliteTransaction, string>? Rewrite { get; init; }

    /// <summary>Run after <see cref="Rewrite"/>.</summary>
    internal string? Finish { get; init; }
}

/// <summary>
/// The schema of club.db (design 3.10), forward only (ADR-0002): a step is never edited
/// once released; a change is a new step with the next number. Hand-written SQL, no ORM.
/// </summary>
public static class Migrations
{
    public static IReadOnlyList<Migration> All { get; } =
    [
        new(1, """
            CREATE TABLE club (
                id            INTEGER PRIMARY KEY CHECK (id = 1),
                name          TEXT    NOT NULL,
                abbreviation  TEXT    NOT NULL,
                created_at    TEXT    NOT NULL,
                coins         INTEGER NOT NULL CHECK (coins >= 0),
                settings_json TEXT    NOT NULL DEFAULT '{}'
            );

            CREATE TABLE card (
                id          INTEGER PRIMARY KEY,
                catalog_id  INTEGER NOT NULL,
                acquired_at TEXT    NOT NULL,
                source      TEXT    NOT NULL,
                state_json  TEXT    NOT NULL DEFAULT '{}'
            );

            CREATE TABLE lineup (
                id         INTEGER PRIMARY KEY,
                name       TEXT    NOT NULL,
                is_active  INTEGER NOT NULL CHECK (is_active IN (0, 1)),
                updated_at TEXT    NOT NULL
            );

            CREATE TABLE lineup_slot (
                lineup_id INTEGER NOT NULL REFERENCES lineup (id),
                slot      INTEGER NOT NULL,
                card_id   INTEGER NOT NULL REFERENCES card (id),
                PRIMARY KEY (lineup_id, slot),
                UNIQUE (lineup_id, card_id)
            );

            CREATE TABLE ledger (
                id           INTEGER PRIMARY KEY,
                at           TEXT    NOT NULL,
                kind         TEXT    NOT NULL,
                coins_delta  INTEGER NOT NULL,
                ref_type     TEXT,
                ref_id       INTEGER,
                note         TEXT
            );
            """),
        // T-120, design 3.10: 75 positions per lineup, a card may repeat, a position may be empty
        // (card_id null); five values per lineup kept as received; one lineup active.
        new(2, """
            ALTER TABLE lineup ADD COLUMN stgy BLOB;
            ALTER TABLE lineup ADD COLUMN abty BLOB;
            ALTER TABLE lineup ADD COLUMN auct BLOB;
            ALTER TABLE lineup ADD COLUMN augh BLOB;
            ALTER TABLE lineup ADD COLUMN autm BLOB;
            ALTER TABLE lineup_slot RENAME TO lineup_slot_v1;
            CREATE TABLE lineup_slot (
                lineup_id INTEGER NOT NULL REFERENCES lineup (id),
                slot      INTEGER NOT NULL CHECK (slot BETWEEN 1 AND 75),
                card_id   INTEGER REFERENCES card (id),
                PRIMARY KEY (lineup_id, slot)
            );
            """)
        {
            Rewrite = LineupPositionsMigration.Run,
            Finish = """
                DROP TABLE lineup_slot_v1;
                CREATE UNIQUE INDEX lineup_one_active ON lineup (is_active) WHERE is_active = 1;
                """,
        },
        // T-119, design 3.6 and 3.10: the matches. Their numbers are never given twice; one is
        // open (started) at a time. ranked is the mode's kind when the match started (REQ-031).
        new(3, """
            CREATE TABLE "match" (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                mode          INTEGER NOT NULL,
                ranked        INTEGER NOT NULL CHECK (ranked IN (0, 1)),
                state         TEXT    NOT NULL CHECK (state IN ('started', 'finished', 'abandoned', 'voided')),
                seed          INTEGER NOT NULL,
                opponent_json TEXT    NOT NULL,
                difficulty    INTEGER NOT NULL,
                period_length INTEGER NOT NULL,
                home          INTEGER NOT NULL CHECK (home IN (0, 1)),
                started_at    TEXT    NOT NULL,
                finished_at   TEXT,
                score_for     INTEGER,
                score_against INTEGER,
                overtime      INTEGER CHECK (overtime IN (0, 1)),
                shootout      INTEGER CHECK (shootout IN (0, 1)),
                outcome       TEXT    CHECK (outcome IN ('win', 'loss', 'overtime_loss')),
                reward        INTEGER NOT NULL DEFAULT 0 CHECK (reward >= 0),
                report_hash   TEXT    UNIQUE
            );
            CREATE UNIQUE INDEX match_one_open ON "match" (state) WHERE state = 'started';
            """),
        // T-125, design 3.10: packs. A card is in the inbox or the collection; the cards a club has
        // already are in the collection. A bought pack keeps its cards (cards_json); its row number,
        // never given twice, is set as its ticket in the purchase's transaction. last_card is the
        // highest card number ever taken, so that none is taken twice.
        new(4, """
            ALTER TABLE card ADD COLUMN pile TEXT NOT NULL DEFAULT 'collection' CHECK (pile IN ('inbox', 'collection'));
            ALTER TABLE club ADD COLUMN last_card INTEGER NOT NULL DEFAULT 0;
            UPDATE club SET last_card = (SELECT COALESCE(MAX(id), 0) FROM card);
            CREATE TABLE pack_open (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                at         TEXT    NOT NULL,
                pack_def   INTEGER NOT NULL,
                cards_json TEXT    NOT NULL,
                ticket     INTEGER UNIQUE,
                opened_at  TEXT
            );
            """),
        // T-152, design 3.10, ADR-0006: the Rivals ladder. ladder has one row per ladder, from the
        // first match on; ladder_match one row per counted match, so that none counts twice;
        // period_history one row per ended period, with its reward.
        new(5, """
            CREATE TABLE ladder (
                mode            TEXT    PRIMARY KEY,
                division        INTEGER NOT NULL CHECK (division BETWEEN 1 AND 6),
                points          INTEGER NOT NULL CHECK (points >= 0),
                streak          INTEGER NOT NULL CHECK (streak >= 0),
                period_no       INTEGER NOT NULL CHECK (period_no >= 1),
                wins            INTEGER NOT NULL CHECK (wins >= 0),
                losses          INTEGER NOT NULL CHECK (losses >= 0),
                overtime_losses INTEGER NOT NULL CHECK (overtime_losses >= 0)
            );
            CREATE TABLE ladder_match (
                match_id  INTEGER PRIMARY KEY,
                mode      TEXT    NOT NULL,
                period_no INTEGER NOT NULL,
                result    TEXT    NOT NULL CHECK (result IN ('win', 'loss', 'overtime_loss', 'abandoned')),
                points    INTEGER NOT NULL,
                at        TEXT    NOT NULL
            );
            CREATE TABLE period_history (
                mode            TEXT    NOT NULL,
                period_no       INTEGER NOT NULL,
                division        INTEGER NOT NULL,
                new_division    INTEGER NOT NULL,
                points          INTEGER NOT NULL,
                wins            INTEGER NOT NULL,
                losses          INTEGER NOT NULL,
                overtime_losses INTEGER NOT NULL,
                tier            INTEGER NOT NULL,
                rewards_json    TEXT    NOT NULL,
                closed_at       TEXT    NOT NULL,
                PRIMARY KEY (mode, period_no)
            );
            """),
        // T-159, design 3.10, R-060: the card type of a card, our own number (config section
        // packs.card_types), sent to the game as PCTY. 0 is the ordinary card, which every card of
        // an earlier schema is. A bought pack keeps the type of each card in cards_json.
        new(6, """
            ALTER TABLE card ADD COLUMN card_type INTEGER NOT NULL DEFAULT 0 CHECK (card_type BETWEEN 0 AND 255);
            """),
        // T-165, REQ-026, R-059: milestones. milestone_progress has one row per milestone that a match
        // has added to (the definitions are in the config file, none is copied here); state 0 in
        // progress, 1 goal reached and the reward waiting, 2 collected. milestone_counted has one row
        // per match that was added, so that no match counts twice.
        new(7, """
            CREATE TABLE milestone_progress (
                milestone_id INTEGER PRIMARY KEY,
                progress     INTEGER NOT NULL CHECK (progress >= 0),
                state        INTEGER NOT NULL CHECK (state BETWEEN 0 AND 2),
                updated_at   TEXT    NOT NULL,
                collected_at TEXT
            );
            CREATE TABLE milestone_counted (
                match_id   INTEGER PRIMARY KEY,
                counted_at TEXT NOT NULL
            );
            """),
        // T-176, design 3.10, ADR-0012: local Champions. champions_run has one row per run, with the
        // length and reward table of the settings when it opened; ended_by is the match that was its
        // last, null while it is open (one at a time). champions_match has one row per match of a run,
        // from its start; result is null until the match is counted.
        new(8, """
            CREATE TABLE champions_run (
                run_no       INTEGER PRIMARY KEY,
                length       INTEGER NOT NULL CHECK (length >= 1),
                rewards_json TEXT    NOT NULL,
                opened_at    TEXT    NOT NULL,
                ended_by     INTEGER,
                closed_at    TEXT
            );
            CREATE UNIQUE INDEX champions_one_open ON champions_run ((ended_by IS NULL)) WHERE ended_by IS NULL;
            CREATE TABLE champions_match (
                match_id   INTEGER PRIMARY KEY,
                run_no     INTEGER NOT NULL REFERENCES champions_run (run_no),
                result     TEXT CHECK (result IN ('win', 'loss', 'overtime_loss', 'abandoned')),
                counted_at TEXT
            );
            """),
    ];
}
