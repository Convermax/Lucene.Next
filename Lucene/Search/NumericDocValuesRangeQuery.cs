namespace Lucene.Search;

/// <summary>
/// A Query over a range of long values
/// </summary>
public abstract class NumericDocValuesRangeQuery : Query
{
    protected readonly string field;
    protected readonly long lowerValue;
    protected readonly long upperValue;
    protected NumericDocValuesRangeQuery(string field, long lowerValue, long upperValue)
    {
        this.field = Objects.RequireNonNull(field);
        this.lowerValue = lowerValue;
        this.upperValue = upperValue;
    }

    /// <summary>
    /// </summary>
    /// <returns>the field this Query applies to</returns>
    public string GetField()
    {
        return field;
    }

    /// <summary>
    /// </summary>
    /// <returns>the lower bound value</returns>
    public long LowerValue()
    {
        return lowerValue;
    }

    /// <summary>
    /// </summary>
    /// <returns>the upper bound value</returns>
    public long UpperValue()
    {
        return upperValue;
    }
}
