using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <see cref="IMatchesIterator"/> over a single term's postings list
/// </summary>
internal class TermMatchesIterator : IMatchesIterator
{
    private int upto;
    private int pos;
    private readonly PostingsEnum pe;
    private readonly Query query;
    /// <summary>
    /// Create a new <see cref="TermMatchesIterator"/> for the given term and postings list
    /// </summary>
    internal TermMatchesIterator(Query query, PostingsEnum pe)
    {
        this.pe = pe;
        this.query = query;
        this.upto = pe.Freq();
    }

    public virtual bool Next()
    {
        if (upto-- > 0)
        {
            pos = pe.NextPosition();
            return true;
        }

        return false;
    }

    public virtual int StartPosition()
    {
        return pos;
    }

    public virtual int EndPosition()
    {
        return pos;
    }

    public virtual int StartOffset()
    {
        return pe.StartOffset();
    }

    public virtual int EndOffset()
    {
        return pe.EndOffset();
    }

    public virtual IMatchesIterator GetSubMatches()
    {
        return null;
    }

    public virtual Query GetQuery()
    {
        return query;
    }
}
