namespace Lucene.Search;

/// <summary>
/// A MatchesIterator that delegates all calls to another MatchesIterator
/// </summary>
public abstract class FilterMatchesIterator : MatchesIterator
{
    /// <summary>
    /// The delegate
    /// </summary>
    protected readonly MatchesIterator @in;
    /// <summary>
    /// Create a new FilterMatchesIterator
    /// </summary>
    /// <param name = "in">the delegate</param>
    protected FilterMatchesIterator(MatchesIterator @in)
    {
        this.@in = @in;
    }

    public virtual bool Next()
    {
        return @in.Next();
    }

    public virtual int StartPosition()
    {
        return @in.StartPosition();
    }

    public virtual int EndPosition()
    {
        return @in.EndPosition();
    }

    public virtual int StartOffset()
    {
        return @in.StartOffset();
    }

    public virtual int EndOffset()
    {
        return @in.EndOffset();
    }

    public virtual MatchesIterator GetSubMatches()
    {
        return @in.GetSubMatches();
    }

    public virtual Query GetQuery()
    {
        return @in.GetQuery();
    }
}
