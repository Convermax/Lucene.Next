namespace Lucene.Store;

/// <summary>
/// Advice regarding the read access pattern.
/// </summary>
public enum ReadAdvice
{
    /// <summary>
    /// Normal behavior. Data is expected to be read mostly sequentially. The system is expected to
    /// cache the hottest pages.
    /// </summary>
    NORMAL,
    /// <summary>
    /// Data is expected to be read in a random-access fashion, either by <see cref="IndexInput.Seek(long)">seeking</see> often and reading relatively short sequences of bytes at once, or by reading data
    /// through the <see cref="IRandomAccessInput"/> abstraction in random order.
    /// </summary>
    RANDOM,
    /// <summary>
    /// Data is expected to be read sequentially with very little seeking at most. The system may read
    /// ahead aggressively and free pages soon after they are accessed.
    /// </summary>
    SEQUENTIAL
}
