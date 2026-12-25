namespace Lucene.QueryParsers.Surround.Query;

/// <summary>
/// Interface for queries that can be nested as subqueries into a span near.
/// </summary>
public interface IDistanceSubQuery
{
    /// <summary>
    /// When DistanceSubQueryNotAllowed returns non null, the reason why the subquery is not allowed
    /// as a distance subquery is returned. <br/>
    /// When DistanceSubQueryNotAllowed returns null <c>AddSpanQueries(SpanNearClauseFactory)</c>
    /// can be used in the creation of the span near clause for the subquery.
    /// </summary>
    string DistanceSubQueryNotAllowed { get; }
    void AddSpanQueries(SpanNearClauseFactory sncf);
}
