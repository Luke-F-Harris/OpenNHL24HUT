namespace Hut.Admin;

/// <summary>
/// Our own list of the component and command names in use, from docs\protocol.md and
/// R-007. Nothing is read from game files. A number that is not listed shows as "?";
/// add it here when it is seen.
/// </summary>
public static class CommandNames
{
    private static readonly Dictionary<ushort, string> Components = new()
    {
        [1] = "Authentication",
        [4] = "GameManager",
        [5] = "Redirector",
        [9] = "Util",
        [28] = "GameReporting",
        [2072] = "GameSetup",
        [2148] = "CardHouse",
        [2168] = "Objectives",
        [2188] = "HutGameModes",
        [30722] = "UserSessions",
    };

    private static readonly Dictionary<(ushort Component, ushort Command), string> Commands = new()
    {
        [(1, 10)] = "login",
        [(5, 1)] = "getServerInstance",
        [(5, 17)] = "getServerInstanceHttp",
        [(9, 1)] = "fetchClientConfig",
        [(9, 2)] = "ping",
        [(9, 7)] = "preAuth",
        [(9, 8)] = "postAuth",
        [(9, 20)] = "filterForProfanity",
        [(28, 2)] = "submitOfflineGameReport",
        [(2072, 10)] = "getOnlineGameSetupConfig",
        [(2072, 50)] = "getMatchmakingGameType",
        [(2072, 100)] = "setTeamInfo",
        [(2148, 305)] = "playGame",
        [(2148, 406)] = "changePlayers",
        [(2148, 700)] = "getAHPrice",
        [(2148, 707)] = "SquadLoad",
        [(2148, 708)] = "SquadSave",
        [(2148, 709)] = "SquadList",
        [(2148, 710)] = "SquadRename",
        [(2148, 712)] = "SquadDelete",
        [(2148, 799)] = "getCollectionInfo",
        [(2148, 802)] = "collectionSearch",
        [(2148, 908)] = "trnmntEligibility",
        [(2148, 1022)] = "specialAbilityCalculation",
        [(2148, 1101)] = "getGameRewards",
        [(2148, 4000)] = "getSquadBattlesSeasonsState",
        [(2148, 4001)] = "getSquadBattlesUserState",
        [(2148, 4002)] = "refreshSquadBattlesOpponents",
        [(2148, 4003)] = "replaySquadBattlesOpponent",
        [(2148, 4004)] = "getSquadBattlesMatchInfo",
        [(2148, 4005)] = "getSquadBattlesRanks",
        [(2148, 4103)] = "getRivalsUserState",
        [(2148, 5004)] = "GetSuperstars",
        [(2188, 8)] = "matchRegisterStart",
        [(2188, 9)] = "matchRegisterFinish",
    };

    /// <summary>"Component.command" as far as known, or "?" for an unlisted component.</summary>
    public static string Of(ushort component, ushort command) =>
        Components.TryGetValue(component, out var name)
            ? $"{name}.{Commands.GetValueOrDefault((component, command), "?")}"
            : "?";
}
