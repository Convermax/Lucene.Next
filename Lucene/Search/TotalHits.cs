namespace Lucene.Search;

/// <summary>
/// Description of the total number of hits of a query. The total hit count can't generally be
/// computed accurately without visiting all matches, which is costly for queries that match lots of
/// documents. Given that it is often enough to have a lower bounds of the number of hits, such as
/// "there are more than 1000 hits", Lucene has options to stop counting as soon as a threshold has
/// been reached in order to improve query times.
/// </summary>
/// <param name="Value">The value of the total hit count. Must be interpreted in the context of <c>Relation</c>.</param>
/// <param name="Relation">Whether <c>Value</c> is the exact hit count, in which case <c>Relation</c> is
///     equal to <c>Relation.EqualTo</c>, or a lower bound of the total hit count, in which case
///     <c>Relation</c> is equal to <c>Relation.GreaterThanOrEqualTo</c>.</param>
public record TotalHits(long Value, TotalHitsRelation Relation) : ValidatedRecord
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected override void Validate()
    {
        if (Value < 0)
        {
            throw new ArgumentException("value must be >= 0, got " + Value);
        }

        Objects.RequireNonNull(Relation);
    }

    public override string ToString()
    {
        return Value + (Relation == TotalHitsRelation.EqualTo ? "" : "+") + " hits";
    }
}

/// <summary>
/// How the <c>TotalHits.Value</c> should be interpreted.
/// </summary>
public enum TotalHitsRelation
{
    /// <summary>
    /// The total hit count is equal to <c>TotalHits.Value</c>.
    /// </summary>
    EqualTo,
    /// <summary>
    /// The total hit count is greater than or equal to <c>TotalHits.Value</c>.
    /// </summary>
    GreaterThanOrEqualTo
}
