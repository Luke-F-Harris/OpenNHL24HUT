namespace Hut.Data;

/// <summary>The club database cannot be used, or a change to it was refused and undone.</summary>
public sealed class ClubStoreException : Exception
{
    public ClubStoreException(string message)
        : base(message)
    {
    }

    public ClubStoreException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
