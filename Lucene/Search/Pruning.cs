namespace Lucene.Search;

/// <summary>
/// Controls <see cref="ILeafFieldComparator"/> how to skip documents
/// </summary>
public enum Pruning
{
    /// <summary>
    /// Not allowed to skip documents.
    /// </summary>
    None,
    /// <summary>
    /// Allowed to skip documents that compare strictly better than the top value, or strictly worse
    /// than the bottom value.
    /// </summary>
    GreaterThan,
    /// <summary>
    /// Allowed to skip documents that compare better than the top value, or worse than or equal to the
    /// bottom value.
    /// </summary>
    GreaterThanOrEqualTo
}
