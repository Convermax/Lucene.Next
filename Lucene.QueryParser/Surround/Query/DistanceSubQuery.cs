namespace Lucene.QueryParsers.Surround.Query;

public interface DistanceSubQuery
{
    /// <summary>
    /// When distanceSubQueryNotAllowed() returns non null, the reason why the subquery is not allowed
    /// as a distance subquery is returned. <br>
    /// When distanceSubQueryNotAllowed() returns null {@link #addSpanQueries(SpanNearClauseFactory)}
    /// can be used in the creation of the span near clause for the subquery.
    /// </summary>
    string DistanceSubQueryNotAllowed();
    void AddSpanQueries(SpanNearClauseFactory sncf);
}
