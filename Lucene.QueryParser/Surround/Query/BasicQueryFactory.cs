using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;

namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Factory for creating basic term queries
/// </summary>
public class BasicQueryFactory
{
    public BasicQueryFactory(int maxBasicQueries)
    {
        this.maxBasicQueries = maxBasicQueries;
        this.queriesMade = 0;
    }

    public BasicQueryFactory() : this(1024)
    {
    }

    private int maxBasicQueries;
    private int queriesMade;
    public virtual int GetNrQueriesMade()
    {
        return queriesMade;
    }

    public virtual int GetMaxBasicQueries()
    {
        return maxBasicQueries;
    }

    public override string ToString()
    {
        return GetType().GetName() + "(maxBasicQueries: " + maxBasicQueries + ", queriesMade: " + queriesMade + ")";
    }

    private bool AtMax()
    {
        return queriesMade >= maxBasicQueries;
    }

    protected virtual void CheckMax()
    {
        lock (this)
        {
            if (AtMax())
                throw new TooManyBasicQueries(GetMaxBasicQueries());
            queriesMade++;
        }
    }

    public virtual TermQuery NewTermQuery(Term term)
    {
        CheckMax();
        return new TermQuery(term);
    }

    public virtual SpanTermQuery NewSpanTermQuery(Term term)
    {
        CheckMax();
        return new SpanTermQuery(term);
    }

    public override int GetHashCode()
    {
        return GetType().GetHashCode() ^ (AtMax() ? 7 : 31 * 32);
    }

    /// <summary>
    /// Two BasicQueryFactory's are equal when they generate the same types of basic queries, or both
    /// cannot generate queries anymore.
    /// </summary>
    public override bool Equals(object obj)
    {
        if (!(obj is BasicQueryFactory other))
            return false;
        return AtMax() == other.AtMax();
    }
}
