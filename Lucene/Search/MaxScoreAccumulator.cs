namespace Lucene.Search;

/// <summary>
/// Maintains the maximum score and its corresponding document id concurrently
/// </summary>
internal sealed class MaxScoreAccumulator
{
    // we use 2^10-1 to check the remainder with a bitwise operation
    private static readonly int DEFAULT_INTERVAL = 0x3ff;
    // scores are always positive
    internal readonly LongAccumulator acc = new LongAccumulator(Math.Max, long.MinValue);
    // non-final and visible for tests
    internal long modInterval;
    internal MaxScoreAccumulator()
    {
        this.modInterval = DEFAULT_INTERVAL;
    }

    internal void Accumulate(long code)
    {
        acc.Accumulate(code);
    }

    internal long GetRaw()
    {
        return acc.Get();
    }
}
