using J2N;

namespace Lucene.Search;

public record TotalHits(long value, TotalHits.Relation relation) : ValidatedRecord
{
    /// <summary>
    /// How the {@link TotalHits#value} should be interpreted.
    /// </summary>
    public enum Relation
    {
        /// <summary>
        /// The total hit count is equal to {@link TotalHits#value}.
        /// </summary>
        EQUAL_TO,
        /// <summary>
        /// The total hit count is greater than or equal to {@link TotalHits#value}.
        /// </summary>
        GREATER_THAN_OR_EQUAL_TO
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected override void Validate()
    {
        if (value < 0)
        {
            throw new ArgumentException("value must be >= 0, got " + value);
        }

        Objects.RequireNonNull(relation);
    }

    public override string ToString()
    {
        return value + (relation == Relation.EQUAL_TO ? "" : "+") + " hits";
    }
}
