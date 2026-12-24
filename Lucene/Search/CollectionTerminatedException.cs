namespace Lucene.Search;

/// <summary>
/// <para>
/// Throw this exception in <c>LeafCollector.Collect(int)</c> to prematurely terminate collection of
/// the current leaf.
/// </para>
/// <para>
/// Note: IndexSearcher swallows this exception and never re-throws it. As a consequence, you
/// should not catch it when calling the different search methods that <see cref="IndexSearcher"/> exposes
/// as it is unnecessary and might hide misuse of this exception.
/// </para>
/// </summary>
public sealed class CollectionTerminatedException : Exception
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public CollectionTerminatedException() : base()
    {
    }

    public Exception FillInStackTrace()
    {
        // never re-thrown so we can save the expensive stacktrace
        return this;
    }
}
