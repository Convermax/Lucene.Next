namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Exception thrown when <see cref="BasicQueryFactory"/> would exceed the limit of query clauses.
/// </summary>
public class TooManyBasicQueries : IOException
{
    public TooManyBasicQueries(int maxBasicQueries) : base("Exceeded maximum of " + maxBasicQueries + " basic queries.")
    {
    }
}
