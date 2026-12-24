namespace Lucene.Store;

public enum DataAccessHint
{
    /// <summary>
    /// The access pattern is completely random
    /// </summary>
    RANDOM,
    /// <summary>
    /// The access pattern is only sequential (forwards-only)
    /// </summary>
    SEQUENTIAL
}
