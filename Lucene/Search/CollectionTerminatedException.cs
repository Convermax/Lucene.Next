namespace Lucene.Search;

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
