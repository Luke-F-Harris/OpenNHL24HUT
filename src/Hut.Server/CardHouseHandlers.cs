using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Jerseys;
using Hut.Core.Lineups;
using Hut.Core.Matches;
using Hut.Core.Opponents;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen: with a saved club that can be used, the entry
/// login succeeds with the fields of R-034 section 5, so the game opens the hub (T-102); else,
/// or when the settings say so, the server answers it as a player who has no team yet. The login
/// that creates a team is answered with success (R-028). The two requests
/// sent beside the entry login accept an empty reply, except the player type stock list,
/// which a player card needs (R-029). The login that creates a team reads catalog.db
/// (read only), chooses the starter squad with the starter squad rules (T-099), and saves
/// the club (name, abbreviation, the 20 cards, the lineup and the starting coins as a
/// ledger row) in club.db in one transaction, replacing a saved club after a backup
/// (T-093). If the catalog is missing or too small, the login fails with the handler
/// error and nothing is saved. The starter pack, the squad and the team requests are
/// answered from the saved club, its cards' fields from the catalog and the rules (T-100).
/// The requests of the hub start (R-034, T-101) are answered with nothing due and nothing
/// listed, from the settings; they do not need a saved club. So are those of the rest of the hub
/// loading (R-035, T-104): the auction house user state. The two mode screens get content from the
/// settings (R-036, T-112): the Squad Battles season and user state and ranks, the Rivals user state
/// and the tutorial flag; the two Rivals reward requests are refused. None of these needs a saved club.
/// The squad reply carries the lineup's overall rating (design 3.7), and the logout that leaving the
/// mode sends gets an empty success (T-106). The listed Squad Battles opponents are teams generated
/// from catalog.db, and a squad request of type 1, or one for a user number other than the one
/// user's, gets the listed team of that user number (T-113, T-129); neither needs a
/// saved club. The own squad is a saved lineup (T-120): the active one, or the one whose number a
/// request of type 0 names; its 75 positions are the lines, 0 where empty, and the values kept with
/// it go back with it. Before a match's setup the ability calculation of the lineup says that nothing changed,
/// and the eligibility check of the modes the settings name lets the match go on (T-114). A save of
/// an edited lineup is checked, stored and answered with the saved squad, and the substitute search
/// lists the club's own cards (T-121). So does the search of My Collection; opening it and selecting a
/// card there get empty successes (T-122). Lineups are listed, created, made active, renamed and
/// deleted, and Ability limits gets an empty success (T-123). The store lists the packs of the
/// settings, sells them for coins only, opens a bought one once and lists the unopened ones, and a
/// revealed card can be sent to the collection (T-126). The opponent of a Rivals setup is answered
/// with its squad and rivals info, and the Rivals post-match information of the one user, asked at
/// every pause of a Rivals match, with the settings' standing (T-150).
/// </summary>
public static partial class CardHouseHandlers
{
    public const ushort Component = 2148;
    public const ushort Login = 101;
    public const ushort Logout = 102;
    public const ushort GetStockInfo = 819;
    public const ushort GetCardEnhancementInfo = 5002;
    public const ushort CreatePack = 401;
    public const ushort ChoosePack = 402;
    public const ushort ConfirmPicks = 404;
    public const ushort PurchasePack = 412;
    public const ushort GetUnopenedPacks = 413;
    public const ushort StoreGetPackTypes = 808;
    public const ushort MoveCards = 307;
    public const ushort GetCards = 414;
    public const ushort DiscardCards = 403;
    public const ushort SquadLoad = 707;
    public const ushort SquadSave = 708;
    public const ushort SquadList = 709;
    public const ushort SquadRename = 710;
    public const ushort SquadDelete = 712;
    public const ushort GetSuperstars = 5004;
    public const ushort CollectionSearch = 802;
    public const ushort GetCollectionInfo = 799;
    public const ushort AhGetPrice = 700;
    public const ushort DeckInfo = 301;
    public const ushort GamerGetInfo = 104;
    public const ushort GetConfig = 106;
    public const ushort ISSearch = 702;
    public const ushort ISGetOffers = 705;
    public const ushort GetDailyRewardsInfo = 817;
    public const ushort TrnmntReqList = 918;
    public const ushort GetCompSeasonQualifierStatus = 1021;
    public const ushort AhGetUserStateInfo = 777;
    public const ushort GetSquadBattlesSeasonsState = 4000;
    public const ushort GetSquadBattlesUserState = 4001;
    public const ushort GetSquadBattlesRanks = 4005;
    public const ushort GetRivalsDivisions = 4100;
    public const ushort GetRivalsPostMatchInfo = 4101;
    public const ushort GetRivalsTiers = 4102;
    public const ushort GetRivalsUserState = 4103;
    public const ushort SetTutorialViewed = 2006;
    public const ushort TrnmntEligibility = 908;
    public const ushort SpecialAbilityCalculation = 1022;
    public const ushort GetRivalsInfoForUser = 4114;

    private const string PackSource = "starter_pack";
    private const string SquadSource = "starter_squad";

    // SquadType REGULAR (R-037 section 3): the club's own squad, by its lineup number.
    private const int RegularSquadType = 0;

    // SquadType SQUAD_BATTLES (R-008 section 3): the squad of a listed opponent.
    private const int OpponentSquadType = 1;

    // An opponent's cards are numbered from here, a hundred numbers for each opponent, so that none
    // carries the number of a card of the club: the game keeps cards by their number (R-029).
    private const long FirstOpponentCardId = 1_000_000_000;
    private const long FirstRivalsCardId = 1_100_000_000;
    private const int CardIdsPerOpponent = 100;

    // StockInfoRequestType (R-029): the player types.
    private const int PlayerTypes = 3;

    /// <param name="starterRules">The starter squad rules (config section starter_club); the shipped ones if null.</param>
    /// <param name="catalogPath">
    /// catalog.db; without a path no club is saved and the pack and squad requests are refused.
    /// </param>
    /// <param name="store">
    /// The club database; without one no club is saved and the pack, squad and team requests are
    /// refused.
    /// </param>
    /// <param name="clock">The time the successful entry login sends; the PC's if null.</param>
    /// <param name="strength">
    /// The weights of the team's overall rating (config section strength.weights); the shipped ones if null.
    /// </param>
    /// <param name="packs">The store's packs and quick-sell values (config section packs); the shipped ones if null.</param>
    /// <param name="rivals">The Rivals opponents (T-150); without them only listed opponents are known.</param>
    /// <param name="groups">The game groups, which tell whether a Rivals match is set up.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config,
        StarterSquadConfig? starterRules = null,
        string? catalogPath = null,
        ClubStore? store = null,
        TimeProvider? clock = null,
        StrengthWeights? strength = null,
        PackConfig? packs = null,
        RivalsOpponents? rivals = null,
        GameManagerHandlers.Groups? groups = null,
        LadderConfig? ladder = null)
    {
        var weights = strength ?? StrengthWeights.Default;
        var starter = starterRules ?? StarterSquadConfig.Default;
        var time = clock ?? TimeProvider.System;
        var packConfig = packs ?? PackConfig.Default;
        var shop = new Shop(config, packConfig, starter, catalogPath, store);
        // With the ladder's rules the Rivals screens show the stored ladder (T-153); without them,
        // the settings' placeholders.
        var screens = ladder is null ? null : new RivalsReplies(config.Rivals, ladder, packConfig);
        SavedLadder Standing() => store?.Load()?.Rivals ?? SavedLadder.Empty;
        return new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, Login)] = request =>
            {
                if (Has(request.Body, "CP", 0))
                {
                    return Entry(config, store, catalogPath, starter, time);
                }

                if (!Has(request.Body, "CP", 1))
                {
                    return NoTeam(config, "not a login this server knows");
                }

                // A failure throws: a missing or too small catalog, or a failed save. The dispatcher
                // answers with the handler error, and no club is saved (the old one stays).
                if (catalogPath is not null && store is not null)
                {
                    var squad = StarterSquad.Choose(CatalogReader.Open(catalogPath).Players(), starter);
                    var result = store.CreateClub(NewClub(
                        squad, Text(request.Body, "NAME"), Text(request.Body, "TMAB"), config.CardHouseStartingCoins));
                    return new BlazeReply(
                        Note: "the team creation login: an empty success, the club saved from the catalog"
                        + (result.BackupPath is null ? "" : $", the old club copied to {result.BackupPath}")
                        + " (R-028, T-093, T-100)");
                }

                return new BlazeReply(Note: "the team creation login: an empty success, nothing saved (R-028)");
            },
            // Leaving the mode. The binary describes no reply message for it; nothing is saved.
            [(Component, Logout)] = _ => new BlazeReply(Note: "the logout: an empty success (T-106)"),
            [(Component, GetStockInfo)] = request => Has(request.Body, "INTY", PlayerTypes)
                ? new BlazeReply(PlayerTypeStock(packConfig.CardTypes), Note: "the player type list with its entry 0: our card types (T-159, R-029)")
                : new BlazeReply(),
            [(Component, GetCardEnhancementInfo)] = _ => new BlazeReply(),

            // The four requests below are refused until a club is saved, and without a club
            // database or a catalog. createPack without a ticket (ENT 0) asks for the starter
            // pack (R-029); with one it opens a bought pack (R-038, T-126).
            [(Component, CreatePack)] = request => Integer(request.Body, "ENT") != 0
                ? shop.Open(request.Body)
                : Saved(store, catalogPath, starter) is not { } saved
                    ? new BlazeReply(Declined: true)
                    : new BlazeReply(
                        new TdfStruct([new TdfField(
                            "CDAT",
                            PlayerCards.All(
                                saved.Cards.Where(c => saved.Packed.Contains(c.Id)),
                                config.CardHouseCardGrade,config.CardHousePlayerType,
                                c => packConfig.QuickSellValue(c.Player.Overall)))]),
                        Note: "the starter pack from the saved club, nothing is saved (R-029)"),
            // The store (R-038, T-126).
            [(Component, StoreGetPackTypes)] = request => shop.PackTypes(request.Body),
            [(Component, PurchasePack)] = request => shop.Buy(request.Body),
            // The picks of a pick-one pack (T-162).
            [(Component, ChoosePack)] = request => shop.Choose(request.Body),
            [(Component, ConfirmPicks)] = request => shop.Confirm(request.Body),
            [(Component, GetUnopenedPacks)] = request => shop.Unopened(request.Body),
            [(Component, MoveCards)] = request => shop.Move(request.Body),
            // The item inbox and quick sell (R-038, T-127).
            [(Component, GetCards)] = request => shop.Inbox(request.Body),
            [(Component, DiscardCards)] = request => shop.Sell(request.Body),
            // By the user number: the setup asks for the other side's team with any type (R-039).
            [(Component, SquadLoad)] = request => Has(request.Body, "TYPE", OpponentSquadType)
                || (UserId(request.Body) != 0 && UserId(request.Body) != config.Login.BlazeId)
                ? rivals?.Find(UserId(request.Body)) is { } matched && catalogPath is not null
                    ? TeamSquad(
                        matched,
                        FirstRivalsCardId + (rivals.CardSlot(matched) * CardIdsPerOpponent),
                        config, starter, CatalogReader.Open(catalogPath), catalogPath,
                        "the squad of the Rivals opponent (R-047, T-150)")
                    : OpponentSquad(request.Body, config, starter, catalogPath, weights)
                : OwnSquad(request.Body, config, store, catalogPath, starter, weights, packConfig),
            // Editing a lineup (R-037, T-121), and the lineup actions of the same save (T-123).
            [(Component, SquadSave)] = request => SaveSquad(request.Body, config, store, catalogPath, starter, weights, packConfig),
            // Managing lineups (R-037, T-123).
            [(Component, SquadList)] = request => Lineups(request.Body, config, store, catalogPath, starter, weights),
            [(Component, SquadRename)] = request => Rename(request.Body, config, store),
            [(Component, SquadDelete)] = request => Delete(request.Body, config, store),
            // Ability limits: no club data. The empty success shows "No superstars" (R-037).
            [(Component, GetSuperstars)] = _ => new BlazeReply(
                Note: "the Ability limits: an empty success, no superstars (R-037, T-123)"),
            [(Component, CollectionSearch)] = request => Search(request.Body, config, store, catalogPath, starter, packConfig),
            // My Collection (R-037, R-038, T-122). Neither reply's fields are described in the
            // binary; an empty success of each was accepted. No club data goes with them.
            [(Component, GetCollectionInfo)] = _ => new BlazeReply(
                Note: "the collection's sets: an empty success, nothing listed (R-037, T-122)"),
            [(Component, AhGetPrice)] = _ => new BlazeReply(
                Note: "the price of a selected card: an empty success, the card's menu opens (R-038, T-122)"),
            [(Component, DeckInfo)] = request => store?.Load() is not { } club
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.DeckInfo(
                        UserId(request.Body),
                        club.Name,
                        club.Abbreviation,
                        club.Coins,
                        config.Hub.DailyRewardSecondsLeft,
                        club.UnopenedPacks.Count,
                        club.Inbox.Count),
                    Note: "the saved club's name, abbreviation, coins and counts (R-029, R-038), no daily reward due (R-034)"),
            [(Component, GamerGetInfo)] = request => store?.Load() is not { } club
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.GamerInfo(UserId(request.Body), club.Name, club.Abbreviation, club.Coins),
                    Note: "the saved club's credits, name and abbreviation (R-029)"),

            // The hub start (R-034). These are answered with or without a saved club: the game
            // asks them only after a successful login, and none of them lists club data.
            [(Component, GetConfig)] = _ => new BlazeReply(
                HubReplies.Config(config.Hub), Note: "the config numbers from the settings (R-034)"),
            [(Component, GetDailyRewardsInfo)] = _ => new BlazeReply(
                HubReplies.DailyRewards(config.Hub), Note: "no daily reward due (R-034)"),
            [(Component, GetCompSeasonQualifierStatus)] = _ => new BlazeReply(
                HubReplies.QualifierStatus(), Note: "no qualifier state (R-034)"),
            [(Component, TrnmntReqList)] = _ => new BlazeReply(
                HubReplies.TournamentRequirements(), Note: "no tournament requirement (R-034)"),
            [(Component, ISGetOffers)] = _ => new BlazeReply(
                HubReplies.Offers(store?.Load()?.Coins ?? 0), Note: "no offer, the saved club's coins (R-034)"),
            [(Component, ISSearch)] = _ => new BlazeReply(
                HubReplies.Search(), Note: "no search result (R-034)"),

            // The rest of the hub loading (R-035): no club data either.
            [(Component, AhGetUserStateInfo)] = _ => config.Hub.AuctionHouseDisabled
                ? new BlazeReply(HubReplies.AuctionHouseDisabled(), Note: "the auction house is disabled (R-035)")
                : new BlazeReply(Note: "the auction house user state: an empty success (R-035)"),

            // The two mode screens (R-036, T-112): placeholders from the settings.
            [(Component, GetSquadBattlesSeasonsState)] = _ => new BlazeReply(
                ModeReplies.SeasonsState(config.SquadBattles, time.GetUtcNow()),
                Note: "the Squad Battles season from the settings (R-036)"),
            [(Component, GetSquadBattlesUserState)] = _ => catalogPath is null
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    ModeReplies.UserState(
                        config.SquadBattles, Opponents(CatalogReader.Open(catalogPath), config, starter, weights)),
                    Note: "the Squad Battles standing from the settings, the opponents generated (R-036, T-113)"),
            // Never an empty success or an empty list: either crashes the game (R-036 section 8).
            [(Component, GetSquadBattlesRanks)] = request => new BlazeReply(
                ModeReplies.Ranks(config.SquadBattles, Season(request.Body, config.SquadBattles)),
                Note: "the Squad Battles ranks from the settings (R-036)"),
            [(Component, GetRivalsUserState)] = _ => screens is null
                ? new BlazeReply(
                    ModeReplies.RivalsState(config.Rivals, time.GetUtcNow()),
                    Note: "the Rivals state from the settings (R-036)")
                : new BlazeReply(
                    screens.State(Standing(), time.GetUtcNow()),
                    Note: "the Rivals state from the stored ladder (T-153)"),
            // Without the ladder: refused, the game shows no popup and its rewards box keeps
            // waiting (R-036 section 8).
            [(Component, GetRivalsDivisions)] = _ => screens is null
                ? new BlazeReply(
                    ErrorCode: config.Rivals.RewardsErrorCode, Note: "the Rivals divisions are refused (R-036)")
                : new BlazeReply(screens.Divisions(), Note: "the Rivals divisions (T-153)"),
            [(Component, GetRivalsTiers)] = request => screens is null
                ? new BlazeReply(
                    ErrorCode: config.Rivals.RewardsErrorCode, Note: "the Rivals tiers are refused (R-036)")
                : new BlazeReply(
                    screens.Tiers(Standing(), !Has(request.Body, "CSCH", 0)),
                    Note: "the Rivals tiers and rewards from the stored ladder (T-153)"),
            // Asked at every pause and period break of a Rivals match (R-051, R-055).
            [(Component, GetRivalsPostMatchInfo)] = request =>
            {
                if (Integer(request.Body, "USER") != config.Login.BlazeId)
                {
                    return new BlazeReply(
                        ErrorCode: config.MatchSetup.RefusalErrorCode, Note: "refused: not the one user (REQ-054)");
                }

                if (screens is null)
                {
                    return new BlazeReply(
                        ModeReplies.RivalsPostMatch(config.Rivals),
                        Note: "the Rivals post-match information from the settings (R-051, T-150)");
                }

                var club = store?.Load();
                var open = club?.Matches.Any(m => m.State == MatchState.Started && m.Started.Mode == ladder!.GameMode);
                return new BlazeReply(
                    screens.PostMatch(club?.Rivals ?? SavedLadder.Empty, open == true),
                    Note: "the Rivals post-match information from the stored ladder (T-153)");
            },
            // How the game reads a viewed tutorial back is unknown, so nothing is saved.
            [(Component, SetTutorialViewed)] = _ => new BlazeReply(
                Note: "a tutorial was viewed: an empty success, nothing saved (R-036)"),

            // Asked while a match is configured, also in Squad Battles (R-042 section 3). Only
            // for the one user and the CPU opponents this server made (REQ-054). In Rivals the
            // division is the Rivals screen's.
            [(Component, GetRivalsInfoForUser)] = request =>
            {
                var user = Integer(request.Body, "USER");
                var battles = config.SquadBattles;
                var matched = rivals?.Find(user) is not null;
                var inRivals = matched || (user == config.Login.BlazeId && groups is { InRivalsSetup: true });
                if (user != config.Login.BlazeId && !matched
                    && (user < battles.FirstOpponentUserId || user >= (long)battles.FirstOpponentUserId + battles.OpponentCount))
                {
                    return new BlazeReply(
                        ErrorCode: config.MatchSetup.RefusalErrorCode,
                        Note: "refused: neither the one user nor a listed opponent (REQ-054)");
                }

                if (!inRivals || ladder is null)
                {
                    return new BlazeReply(
                        MatchSetupReplies.RivalsInfo(config.MatchSetup, user, inRivals ? config.Rivals.Division : null),
                        Note: "a placeholder rivals info of the user (R-042, T-131)");
                }

                // The one user's division and record of every counted match; the CPU opponent is
                // of the same division and has played nothing.
                var standing = Standing();
                var counted = user == config.Login.BlazeId ? standing.Matches : [];
                return new BlazeReply(
                    MatchSetupReplies.RivalsInfo(
                        user,
                        standing.State.Division,
                        counted.Count(m => m.Result == LadderResult.Win),
                        counted.Count(m => m.Result is LadderResult.RegulationLoss or LadderResult.Abandoned),
                        counted.Count(m => m.Result == LadderResult.OvertimeLoss)),
                    Note: "the rivals info from the stored ladder (T-153)");
            },

            // Before match setup (R-036, R-037, T-114): no club data, and nothing is saved.
            [(Component, SpecialAbilityCalculation)] = request => new BlazeReply(
                MatchSetupReplies.Abilities(config.MatchSetup, UserId(request.Body), Integer(request.Body, "SQID")),
                Note: "the ability calculation: nothing changed (R-036, T-114)"),
            [(Component, TrnmntEligibility)] = request =>
                config.MatchSetup.GameModes.Any(mode => Has(request.Body, "GMOD", mode))
                    ? new BlazeReply(
                        MatchSetupReplies.Eligibility(Integer(request.Body, "TID")),
                        Note: "the lineup may play (R-036, T-114)")
                    : new BlazeReply(Declined: true),
        };
    }

    // R-034 section 5: success, ERMC absent, makes the game open the hub, which then needs the
    // squad (section 6). So the entry succeeds only for a club the squad reply can be built from in
    // full; anything else, a failure to read it included, keeps the "no team" answer (T-102).
    private static BlazeReply Entry(
        BlazeConfig config, ClubStore? store, string? catalogPath, StarterSquadConfig starter, TimeProvider clock)
    {
        if (!config.Entry.OpenSavedClub)
        {
            return NoTeam(config, "the saved club is switched off (open_saved_club)");
        }

        SavedSquad? saved;
        try
        {
            if (store?.Load() is not { } club)
            {
                return NoTeam(config, "no club is saved");
            }

            saved = Saved(store, catalogPath, starter);
            // Empty lineup positions are the owner's choice (T-120); a card without a player is not.
            if (saved is null || saved.Cards.Count != club.Cards.Count)
            {
                return NoTeam(
                    config,
                    $"the saved club cannot be used: the catalog gives {saved?.Cards.Count ?? 0} of {club.Cards.Count} cards");
            }
        }
        catch (Exception e)
        {
            // Whatever is wrong with the files, a success would lead into the hub without a squad.
            return NoTeam(config, $"the saved club cannot be used: {e.Message}");
        }

        return new BlazeReply(
            new TdfStruct(
            [
                new TdfField("ABBR", new TdfText(saved.Club.Abbreviation)),
                new TdfField("COND", new TdfInteger(config.Entry.ConsecutiveDays)),
                new TdfField("NAME", new TdfText(saved.Club.Name)),
                // The PC's time, in seconds since 1970 (UTC): the unit is inferred.
                new TdfField("TNOW", new TdfInteger(clock.GetUtcNow().ToUnixTimeSeconds())),
                new TdfField("UID", new TdfInteger(config.Login.BlazeId)),
            ]),
            Note: "the entry login: success for the saved club (R-034, T-102)");
    }

    // The club's own squad from one of its lineups. A number no lineup has is refused.
    private static BlazeReply OwnSquad(
        TdfStruct body,
        BlazeConfig config,
        ClubStore? store,
        string? catalogPath,
        StarterSquadConfig starter,
        StrengthWeights weights,
        PackConfig packs)
    {
        if (Saved(store, catalogPath, starter) is not { } saved)
        {
            return new BlazeReply(Declined: true);
        }

        var wanted = Integer(body, "SQID");
        var lineup = wanted == 0 || Integer(body, "TYPE") != RegularSquadType
            ? saved.Club.ActiveLineup
            : saved.Club.Lineups.FirstOrDefault(l => l.Id == wanted);
        if (lineup is null)
        {
            return new BlazeReply(Declined: true, Note: "the club has no lineup of this number (T-120)");
        }

        var (positions, rating) = Played(saved, lineup, weights);
        // The squad lists the lineup's cards only: the game takes each card listed to be in the
        // lineup and refuses to add it (T-121). The rest of the club is found by the search (802).
        var listed = saved.Cards.Where(c => positions.Contains(c.Id)).ToList();
        return new BlazeReply(
            SquadReplies.Squad(
                listed,
                positions,
                config.CardHouseCardGrade, config.CardHousePlayerType,
                UserId(body),
                saved.Club.Name,
                saved.Club.Abbreviation,
                rating,
                Jerseys(config.Jerseys.ClubTeam, config, catalogPath!),
                // The logo stays the club's, whichever cards play.
                SquadReplies.LogoTeam(saved.Cards),
                squadId: lineup.Id,
                active: lineup.IsActive,
                kept: LineupFields.Kept(lineup.Values, config.DefaultStrategies),
                quickSell: c => packs.QuickSellValue(c.Player.Overall)),
            Note: "the squad from the saved club (R-029): a saved lineup (T-120) with its overall rating (T-106)");
    }

    // The jerseys of a team of the roster (R-043, T-137): the club's is the one of the settings, an
    // opponent's the one its logo shows.
    private static SquadJerseys Jerseys(int team, BlazeConfig config, string catalogPath) =>
        JerseyRule.For(team, CatalogReader.Open(catalogPath).StockJerseys(), config.Jerseys.FallbackTeam);

    // A lineup's positions as they are played, with its overall rating (design 3.7): a card the
    // catalog gives no player for leaves its positions empty.
    private static (List<long> Positions, int Overall) Played(
        SavedSquad saved, SavedLineup lineup, StrengthWeights weights)
    {
        var overall = saved.Cards.ToDictionary(c => c.Id, c => c.Player.Overall);
        var positions = lineup.Positions.Select(card => overall.ContainsKey(card) ? card : 0).ToList();
        return (
            positions,
            TeamStrength.OverallOfLineup(
                positions.Select(card => card == 0 ? (int?)null : overall[card]).ToList(), weights));
    }

    // The same catalog and settings give the same teams, so the list (4001) and a squad asked for
    // later (707) agree without anything being kept.
    private static IReadOnlyList<Opponent> Opponents(
        CatalogReader catalog, BlazeConfig config, StarterSquadConfig starter, StrengthWeights weights) =>
        OpponentSquads.Generate(catalog.Players(), starter, config.SquadBattles, weights);

    // The squad of a listed opponent, found by the user number the request names. On the mode screen
    // the squad number is the opponent's pool number (R-036 section 2), but the setup also asks with
    // another or with 0 (R-039 section 5), so it is not compared. A user number no listed opponent
    // has is refused with the error of the settings, never with an empty success (REQ-054).
    private static BlazeReply OpponentSquad(
        TdfStruct body, BlazeConfig config, StarterSquadConfig starter, string? catalogPath, StrengthWeights weights)
    {
        if (catalogPath is null)
        {
            return new BlazeReply(Declined: true);
        }

        var catalog = CatalogReader.Open(catalogPath);
        var found = Opponents(catalog, config, starter, weights)
            .Select((opponent, at) => (Team: opponent, At: at))
            .Where(o => Has(body, "UID", o.Team.UserId))
            .ToList();
        if (found.Count == 0)
        {
            return new BlazeReply(
                ErrorCode: config.SquadBattles.UnknownOpponentErrorCode,
                Note: "no listed opponent has this user number (T-113, T-129)");
        }

        var (team, place) = found[0];
        return TeamSquad(
            team,
            FirstOpponentCardId + (place * CardIdsPerOpponent),
            config, starter, catalog, catalogPath,
            $"the squad of listed opponent {place + 1}, generated from the catalog (R-036, T-113)");
    }

    // The squad reply of a generated team, its cards numbered from the one after the given number.
    private static BlazeReply TeamSquad(
        Opponent team,
        long cardsAfter,
        BlazeConfig config,
        StarterSquadConfig starter,
        CatalogReader catalog,
        string catalogPath,
        string note)
    {
        var teams = catalog.TeamIds();
        var cards = team.Cards
            .Select((card, n) => new OwnedCard(
                cardsAfter + n + 1,
                CardPlayer.From(card.Player, starter, teams)
                    ?? throw new InvalidOperationException("An eligible player gave no card.")))
            .ToList();
        return new BlazeReply(
            SquadReplies.Squad(
                cards,
                LineupShape.Fill(cards.Select(c => (c.Id, c.Player.Position)).ToList()),
                config.CardHouseCardGrade, config.CardHousePlayerType,
                team.UserId,
                team.Club.Name,
                team.Club.Abbreviation,
                team.Overall,
                Jerseys(team.Club.Logo, config, catalogPath),
                team.Club.Logo,
                team.PoolId,
                // Without them every faceoff spot of its special teams is its first card (T-138).
                kept: LineupFields.Kept(LineupValues.None, config.DefaultStrategies)),
            Note: note);
    }

    // The season the ranks were asked for, if the request names one that fits the reply's field.
    private static long Season(TdfStruct body, SquadBattlesConfig battles) =>
        body.Fields.FirstOrDefault(f => f.Tag == "SEAS")?.Value is TdfInteger { Value: >= 0 and <= ushort.MaxValue } season
            ? season.Value
            : battles.SeasonId;

    private static BlazeReply NoTeam(BlazeConfig config, string why) => new(
        ErrorCode: config.CardHouseLoginErrorCode,
        Note: $"the card login's configured \"no team\" answer (R-027): {why}");

    // The cards are the squad's players in the rules' order (by position, the pack's cards first),
    // numbered by their place from 1 (0 means no card); the lineup's positions are filled with
    // each position's players in that order.
    private static NewClub NewClub(StarterSquad squad, string name, string abbreviation, long coins)
    {
        var cards = squad.Cards
            .Select((card, at) => (
                Card: new NewCard(at + 1, card.Player.GameId, card.InPack ? PackSource : SquadSource),
                card.Player.Position))
            .ToList();
        return new NewClub(
            name,
            abbreviation,
            coins,
            cards.Select(c => c.Card).ToList(),
            LineupShape.Fill(cards.Select(c => (c.Card.Id, c.Position)).ToList()));
    }

    // The saved club's cards with their players from the catalog and the rules; a card whose
    // player the catalog no longer holds, or cannot make a card of, is left out. A missing
    // or unreadable catalog throws (the handler error).
    private static SavedSquad? Saved(ClubStore? store, string? catalogPath, StarterSquadConfig starter)
    {
        if (store?.Load() is not { } club || catalogPath is null)
        {
            return null;
        }

        var catalog = CatalogReader.Open(catalogPath);
        var teams = catalog.TeamIds();
        var byGameId = catalog.Players(club.Cards.Select(c => c.CatalogId))
            .Select(p => CardPlayer.From(p, starter, teams))
            .OfType<CardPlayer>()
            .ToDictionary(p => p.GameId);
        var cards = club.Cards
            .Where(c => byGameId.ContainsKey(c.CatalogId))
            .Select(c => new OwnedCard(c.Id, byGameId[c.CatalogId], c.CardType))
            .ToList();
        if (cards.Count == 0)
        {
            return null;
        }

        var packed = club.Cards.Where(c => c.Source == PackSource).Select(c => c.Id).ToHashSet();
        return new SavedSquad(club, cards, packed, club.Inbox.Select(c => c.Id).ToHashSet());
    }

    // Inbox: the cards revealed and not yet sent to the collection (R-038, T-127).
    private sealed record SavedSquad(
        SavedClub Club, IReadOnlyList<OwnedCard> Cards, IReadOnlySet<long> Packed, IReadOnlySet<long> Inbox);

    private static string Text(TdfStruct body, string tag) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfText text ? text.Value : "";

    private static long UserId(TdfStruct body) => Integer(body, "UID");

    // The request's number, or 0 if it names none.
    private static long Integer(TdfStruct body, string tag) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfInteger number ? number.Value : 0;

    // R-029 section 2: building a player card reads entry 0 of this list without checking
    // that it exists; the list itself may be empty.
    // T-159: entry 0 holds one StockInfo per card type of our own, its ID (a card's PCTY) and its
    // name NAM1 (R-029 section 2, R-060). Only those two fields are set; whether the game also needs
    // ARTD, META or NAM2 is unknown until the game check of T-160.
    private static TdfStruct PlayerTypeStock(IReadOnlyList<CardType> types) => new(
    [
        new TdfField("INTY", new TdfInteger(PlayerTypes)),
        new TdfField("STIF", new TdfMap(
            TdfType.Integer,
            TdfType.List,
            [(new TdfInteger(0), new TdfList(
                TdfType.Message,
                types.Select(t => (TdfValue)new TdfStruct(
                [
                    new TdfField("ID", new TdfInteger(t.Id)),
                    new TdfField("NAM1", new TdfText(t.Name)),
                ])).ToList()))])),
    ]);

    // Whether the request's field is that number. R-028 section 3: "Open starter pack"
    // sends the login with createPlayer (CP) 1; the entry sends it with 0.
    private static bool Has(TdfStruct body, string tag, long value) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfInteger number && number.Value == value;
}
