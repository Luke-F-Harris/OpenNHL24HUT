namespace Hut.Core.Starter;

/// <summary>A small generator of our own, so a seed gives the same choice on every machine and .NET version.</summary>
internal sealed class SeededRandom(int seed)
{
    private ulong state = unchecked((ulong)seed);

    /// <summary>Puts the items into an order that depends only on the seed and the draws made before.</summary>
    public void Shuffle<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = (int)(Next() % (ulong)(i + 1));
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    /// <summary>A number from 0 to below the bound, which is above 0.</summary>
    public int Below(int bound) => (int)(Next() % (ulong)bound);

    private ulong Next()
    {
        unchecked
        {
            var z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
