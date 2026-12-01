using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// A card of the saved club with its player: the card's number is the club's, the player
/// is looked up in the temporary player list by the card's catalog number (the player's
/// game number, design 3.9).
/// </summary>
public sealed record OwnedCard(long Id, PlayerEntry Player);
