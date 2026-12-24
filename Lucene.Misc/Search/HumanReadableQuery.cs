using Lucene.Search;

namespace Lucene.Misc.Search;

/// <summary>
/// A simple query wrapper for debug purposes. Behaves like the given query, but when printing to a
/// string, it will prepend the description parameter to the query output.
/// </summary>
public sealed class HumanReadableQuery : Query
{
    private readonly Query @in;
    private readonly string description;
    /// <summary>
    /// Create a new HumanReadableQuery
    /// </summary>
    /// <param name = "in">the query to wrap</param>
    /// <param name = "description">a human-readable description, used in toString()</param>
    public HumanReadableQuery(Query @in, string description)
    {
        this.@in = @in;
        this.description = description;
    }

    /// <summary>
    /// </summary>
    /// <returns>the wrapped Query</returns>
    public Query GetWrappedQuery()
    {
        return @in;
    }

    /// <summary>
    /// </summary>
    /// <returns>the query description</returns>
    public string GetDescription()
    {
        return description;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return @in;
    }

    public override string ToString(string field)
    {
        return this.GetDescription() + ":" + @in.ToString(field);
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && @in.Equals(((HumanReadableQuery)other).@in);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        throw new NotSupportedException("HumanReadableQuery does not support #createWeight()");
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + @in.GetHashCode();
    }
}
