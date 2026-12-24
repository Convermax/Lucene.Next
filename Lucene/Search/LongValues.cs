namespace Lucene.Search;

public abstract class LongValues
{
    /// <summary>
    /// Get the long value for the current document
    /// </summary>
    public abstract long LongValue();
    /// <summary>
    /// Advance this instance to the given document id
    /// </summary>
    /// <returns>true if there is a value for this document</returns>
    public abstract bool AdvanceExact(int doc);
}
