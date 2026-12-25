namespace Lucene.Search;

/// <summary>
/// A MatchesIterator that delegates all calls to another MatchesIterator
/// </summary>
public abstract class FilterMatchesIterator : IMatchesIterator
{
    /// <summary>
    /// The delegate
    /// </summary>
    protected readonly IMatchesIterator @in;
    /// <summary>
    /// Create a new FilterMatchesIterator
    /// </summary>
    /// <param name = "in">the delegate</param>
    protected FilterMatchesIterator(IMatchesIterator @in)
    {
        this.@in = @in;
    }

    public virtual bool Next()
    {
        return @in.Next();
    }

    public virtual int StartPosition => @in.StartPosition;

    public virtual int EndPosition => @in.EndPosition;

    public virtual int StartOffset => @in.StartOffset;

    public virtual int EndOffset => @in.EndOffset;

    public virtual IMatchesIterator GetSubMatches()
    {
        return @in.GetSubMatches();
    }

    public virtual Query Query => @in.Query;
}
