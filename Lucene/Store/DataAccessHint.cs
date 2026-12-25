namespace Lucene.Store;

/// <summary>
/// Hint on the data access pattern likely to be used
/// </summary>
public enum DataAccessHint
{
    /// <summary>
    /// The access pattern is completely random
    /// </summary>
    Random,
    /// <summary>
    /// The access pattern is only sequential (forwards-only)
    /// </summary>
    Sequential
}
