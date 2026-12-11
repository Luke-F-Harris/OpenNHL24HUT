using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The replies the game needs between choosing a match and creating the game group (T-114, R-036
/// sections 2 and 3, R-037 on 1022). The fields are those of the binary's reply descriptions that
/// were sent when the game went on; which of them it needs was not narrowed down.
/// </summary>
public static class MatchSetupReplies
{
    // Blaze::GameSetup::GameType GAME_TYPE_PLAY_CPU (R-010).
    private const long PlayAgainstCpu = 1;

    // Blaze::GameSetup::Position 0 to 5: the six single positions.
    private const int SinglePositions = 6;

    // MatchmakingResponseType PLAY_LOCAL_GAME (R-010): the match is played on this PC.
    private const long PlayLocalGame = 17;

    // MatchmakingClientRequestType SET_CPU_GAMETYPE (R-054): without PLAY_LOCAL_GAME the game makes
    // a game of its own, which Rivals needs (R-050).
    private const long SetCpuGameType = 16;

    // SpecialAbilityCalculationResponse::AutoActivateCode AUTO_ACTIVATE_NOTHING_CHANGED.
    private const long NothingChanged = 1;

    /// <summary>The 1022 reply: nothing about the lineup's abilities changed, none is to be activated.</summary>
    public static TdfStruct Abilities(MatchSetupConfig setup, long user, long squad) => new(
    [
        Number("AACD", NothingChanged),
        Number("APLM", setup.AbilityPointLimit),
        Number("CUAP", 0),
        Number("HATA", 0),
        Number("SQID", squad),
        Number("UID", user),
    ]);

    /// <summary>The 908 reply: the lineup may play, no captcha, no message.</summary>
    public static TdfStruct Eligibility(long tournament) => new(
    [
        Number("CAPT", 0),
        Number("ELBL", 1),
        Text("MESG", ""),
        Number("TID", tournament),
    ]);

    /// <summary>
    /// The 2072/10 reply. The only kind of game offered is play against the CPU, with one client,
    /// one controller and one user, and no setup matchmaking (REQ-054). None of that is a setting,
    /// nor are OOGS 1, ORDR 0 and OTMR 0, without which the game offers no Ready or never starts
    /// the offline match (T-131, R-042 section 2).
    /// </summary>
    public static TdfStruct SetupConfiguration(MatchSetupConfig setup) => new(
    [
        Number("GSOT", setup.OperationTimeout),
        Message("OCFG", Number("OENA", 0)),
        TeamEditing("OCTC"),
        new TdfField("OGCM", new TdfMap(
            TdfType.Integer,
            TdfType.Message,
            [(new TdfInteger(PlayAgainstCpu), new TdfStruct(
            [
                Number("GISS", 1),
                Number("GMCL", 1),
                Number("GMCO", 1),
                Number("GPME", 0),
                new TdfField("PGTK", new TdfList(TdfType.Text, [])),
                Number("SGCL", 1),
                Number("SGCO", 1),
            ]))])),
        Text("OGNP", setup.GroupName),
        Number("OMCO", 1),
        Number("OMCS", 1),
        Number("OMLC", 1),
        Number("OMRG", 1),
        Number("OOGS", 1),
        Positions("OPSE"),
        Positions("OPSV"),
        Number("ORDR", 0),
        new TdfField("OSTM", new TdfMap(TdfType.Integer, TdfType.Message, [])),
        Text("OTMD", ""),
        Text("OTMP", setup.TemplateName),
        Number("OTMR", 0),
        Number("OUSS", 0),
        TeamEditing("OUTC"),
        Number("OUTD", 1),
        // NO_SETUP_MATCHMAKING.
        Number("SGMM", 0),
    ]);

    /// <summary>The 2072/40 reply: no matchmaking settings (T-131, R-042 section 3).</summary>
    public static TdfStruct Preview(MatchSetupConfig setup) => new(
    [
        Number("MMJS", setup.PreviewMmjs),
        Number("MMPC", setup.PreviewMmpc),
        Number("MMSI", setup.PreviewMmsi),
        new TdfField("MMSL", new TdfList(TdfType.Message, [])),
    ]);

    /// <summary>
    /// The 2072/50 reply: play a local game against the CPU (R-042 section 3). It carries no game
    /// attributes, so the difficulty and period length the player chose stand. None of it is a
    /// setting: nothing but a local game is offered (REQ-054).
    /// </summary>
    public static TdfStruct LocalGame() => GameKind(PlayLocalGame, []);

    /// <summary>
    /// The 2072/50 reply in Rivals (T-150, R-050, R-051). In the setup group: set up a game against
    /// the CPU, on which the game makes its own. In that game: play a local one. Both carry the
    /// period length, as the runs did: the Rivals setup does not ask the player for it.
    /// </summary>
    /// <param name="difficulty">
    /// The CPU difficulty of the ladder's division (REQ-043, T-153): the game takes it from this
    /// attribute instead of the player's choice (R-042 section 3). Null sends none.
    /// </param>
    public static TdfStruct RivalsGame(bool ownGame, int periodLength, int? difficulty = null)
    {
        static TdfStruct Attribute(string name, int value) =>
            new([Text("NAME", name), Text("VALU", value.ToString(CultureInfo.InvariantCulture))]);
        List<TdfValue> attributes = [Attribute("NHL_PeriodLength", periodLength)];
        if (difficulty is { } level)
        {
            attributes.Add(Attribute("NHL_SkillLevel", level));
        }

        return GameKind(ownGame ? PlayLocalGame : SetCpuGameType, attributes);
    }

    private static TdfStruct GameKind(long kind, IReadOnlyList<TdfValue> attributes) => new(
    [
        new TdfField("ATRL", new TdfList(TdfType.Message, [.. attributes])),
        new TdfField("MMRL", new TdfList(TdfType.Integer, [new TdfInteger(kind)])),
        Number("MPGT", PlayAgainstCpu),
        Number("MPTH", 0),
        Number("MPTL", 0),
        Text("SCNR", ""),
        Number("TEAM", 0),
        Number("XPLY", 0),
    ]);

    /// <summary>The 2148/4114 reply: a placeholder standing of the asked user (R-042 section 3).</summary>
    /// <param name="division">The division sent; the settings' if null.</param>
    public static TdfStruct RivalsInfo(MatchSetupConfig setup, long user, int? division = null) => new(
    [
        Number("DVID", division ?? setup.RivalsInfoDivision),
        Number("LOSS", setup.RivalsInfoLosses),
        Number("OTLS", setup.RivalsInfoOvertimeLosses),
        Number("USER", user),
        Number("WINS", setup.RivalsInfoWins),
    ]);

    /// <summary>The 4114 reply of a Rivals setup, with a division and a record (T-153).</summary>
    public static TdfStruct RivalsInfo(long user, int division, int wins, int losses, int overtimeLosses) => new(
    [
        Number("DVID", division),
        Number("LOSS", losses),
        Number("OTLS", overtimeLosses),
        Number("USER", user),
        Number("WINS", wins),
    ]);

    // OnlineTeamTypeConfig as run: lines and strategies may be edited, team information and
    // starting lines not.
    private static TdfField TeamEditing(string tag) => Message(
        tag, Number("TEIN", 0), Number("TELI", 1), Number("TESL", 0), Number("TEST", 1));

    private static TdfField Positions(string tag) => new(tag, new TdfList(
        TdfType.Integer, Enumerable.Range(0, SinglePositions).Select(p => (TdfValue)new TdfInteger(p)).ToList()));

    private static TdfField Message(string tag, params TdfField[] fields) => new(tag, new TdfStruct(fields));

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));
}
