namespace Lucene.Index;

/// <summary>
/// Options for skip indexes on doc values.
/// </summary>
public enum DocValuesSkipIndexType
{
    /// <summary>
    /// No skip index should be created.
    /// </summary>
    None,
    /// <summary>
    /// Record range of values. This is suitable for <see cref="DocValuesType.Numeric"/>, <see cref="DocValuesType.SortedNumeric"/>, <see cref="DocValuesType.Sorted"/> and <see cref="DocValuesType.SortedSet"/> doc values, and will record the min/max values per range of doc IDs.
    /// </summary>
    Range
}

public static class DocValuesSkipIndexTypeExtensions
{
    public static bool IsCompatibleWith(this DocValuesSkipIndexType type, DocValuesType dvType)
    {
        switch (type)
        {
            case DocValuesSkipIndexType.None:
                return true;
            case DocValuesSkipIndexType.Range:
                return dvType == DocValuesType.Numeric || dvType == DocValuesType.SortedNumeric || dvType == DocValuesType.Sorted || dvType == DocValuesType.SortedSet;
            default:
                throw new NotImplementedException();
        }
    }
}
