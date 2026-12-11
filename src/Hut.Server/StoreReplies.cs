using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// A pack as the store (808) or the unopened packs (413) list it. A definition's number, texts,
/// picture and coin price, or what is left of them when the definition is gone.
/// </summary>
/// <param name="Section">The list the game puts it in (FOLD, R-038 section 3): 1, 2, or 3 for an unopened pack.</param>
/// <param name="Ticket">The number an unopened pack is opened by (ENT); 0 in the store.</param>
/// <param name="Picks">For a pick-one pack (T-162) how many cards are kept; 0 for any other pack.</param>
public sealed record ListedPack(
    long Id, string Name, string Description, string Art, int Section, long Price, int Cards, long Ticket, int Picks = 0);

/// <summary>
/// The replies of the store (T-126, R-038 section 3). Every pack has one price, in coins: its points
/// price (PREC) and its console store product (DIME) are 0, so the game shows no other button, and
/// no entry is of the points list (REQ-114). The fields are the set a run accepted; which of them the
/// game needs was not tried.
/// </summary>
public static class StoreReplies
{
    /// <summary>The list of the unopened packs.</summary>
    public const int UnopenedSection = 3;

    // R-038: the page size sent with the unopened packs; paging was not tried.
    private const int PageSize = 20;

    // R-038: 3 and 4 were sent, with no visible effect.
    private const int Level = 3;

    // The game's pack kind CHOICE (T-162, read in the game's code: a pack of kind 8 is a choice pack).
    private const int ChoiceLevel = 8;

    /// <summary>The 808 reply: the coins, no points, the packs, the time and the unopened packs.</summary>
    public static TdfStruct PackTypes(long coins, IEnumerable<ListedPack> packs, int unopened, long now) => new(
    [
        Field("CRED", coins),
        Field("PREC", 0),
        new TdfField("PTPS", Entries(packs)),
        Field("SVTM", now),
        Field("TOTL", unopened),
    ]);

    /// <summary>The 412 reply: the coins left, the bought pack's ticket and the unopened packs.</summary>
    public static TdfStruct Purchase(long coins, long ticket, long pack, int unopened, long now) => new(
    [
        Field("CRED", coins),
        Field("ENT", ticket),
        Field("NUPK", unopened),
        Field("PID", pack),
        // No limit on the quantity.
        Field("PKQT", -1),
        Field("PREC", 0),
        Field("SRVT", now),
    ]);

    /// <summary>The 401 reply of an opened pack: its cards and what is left.</summary>
    public static TdfStruct Opened(TdfList cards, long coins, long ticket, int unopened, long now) => new(
    [
        new TdfField("CDAT", cards),
        Field("CRED", coins),
        Field("ENT", ticket),
        Field("NUM", cards.Items.Count),
        Field("NUPK", unopened),
        Field("PKQT", -1),
        Field("SRVT", now),
    ]);

    /// <summary>
    /// The 401 reply of a pick-one pack (T-162): the cards offered, in one round, with the number to
    /// keep. The fields RUND (the choice flag), NRND, CRRD, NSEL and NCRD are those of
    /// CreatePackResponse (R-029 section 4: with RUND, NRND must differ from CRRD). Which of them the
    /// game needs is what the T-162 run shows.
    /// </summary>
    public static TdfStruct Offered(TdfList cards, long coins, long ticket, int unopened, long now, int picks) => new(
    [
        new TdfField("CDAT", cards),
        Field("CRED", coins),
        Field("CRRD", 0),
        Field("ENT", ticket),
        Field("NCRD", cards.Items.Count),
        Field("NRND", 1),
        Field("NSEL", picks),
        Field("NUM", cards.Items.Count),
        Field("NUPK", unopened),
        Field("PKQT", -1),
        new TdfField("RUND", new TdfInteger(1)),
        Field("SRVT", now),
    ]);

    /// <summary>The 413 reply: the unopened packs of one page, and how many there are.</summary>
    public static TdfStruct Unopened(long page, IEnumerable<ListedPack> packs, int total) => new(
    [
        Field("CPGE", page),
        Field("PAGE", PageSize),
        Field("TOTL", total),
        new TdfField("UNOP", Entries(packs)),
    ]);

    /// <summary>The 414 reply: the cards of the item inbox of one page, and how many there are.</summary>
    public static TdfStruct Inbox(long page, TdfList cards, int total) => new(
    [
        new TdfField("CDAT", cards),
        Field("CPGE", page),
        Field("PAGE", PageSize),
        Field("TOTL", total),
    ]);

    /// <summary>The 403 reply: the cards removed, the coins now and the cards left in the inbox.</summary>
    public static TdfStruct Sold(IReadOnlyList<long> removed, long coins, int inbox) => new(
    [
        new TdfField("CID", new TdfList(TdfType.Integer, removed.Select(id => (TdfValue)new TdfInteger(id)).ToList())),
        Field("CRED", coins),
        Field("NMUA", inbox),
    ]);

    private static TdfList Entries(IEnumerable<ListedPack> packs) => new(
        TdfType.Message,
        packs.Select(pack => (TdfValue)Entry(pack)).ToList());

    // StorePackTypeData (R-038 section 3), in the order of its tags.
    internal static TdfStruct Entry(ListedPack pack) => new(
    [
        Field("ANIM", 0),
        Text("ARTS", pack.Art),
        Field("AVL", 1),
        Text("BOND", ""),
        Field("CCST", pack.Price),
        Text("DCEX", ""),
        Field("DIME", 0),
        Text("DSCR", pack.Description),
        // No time limit.
        Field("END", 0),
        Field("ENT", pack.Ticket),
        Field("FOLD", pack.Section),
        // -1: no limit on the quantity; with 0 the buy button would be off.
        Field("GQTY", -1),
        Field("ID", pack.Id),
        // LEVL is the pack kind (T-162, R-058 "PackType"): the game's own code makes a pack a choice
        // pack when it is 8 (CHOICE), and reads NRND and NSEL as its rounds and picks.
        Field("LEVL", pack.Picks > 0 ? ChoiceLevel : Level),
        Text("NAME", pack.Name),
        Field("NCRD", pack.Picks > 0 ? pack.Cards : 0),
        Field("NHLP", 0),
        // The number of rare cards: our packs promise none.
        Field("NMRR", 0),
        Field("NMTL", pack.Cards),
        Field("NRND", pack.Picks > 0 ? 1 : 0),
        Field("NSEL", pack.Picks),
        new TdfField("ODDS", new TdfList(TdfType.Message, [])),
        Field("ODTM", 0),
        Field("PREC", 0),
        Field("RWD", 0),
        Field("STRT", 0),
        Field("STTE", 0),
        Field("UOPD", 0),
        Field("USQR", -1),
        Field("USQU", -1),
    ]);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));
}
