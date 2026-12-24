namespace Lucene.Index;

/// <summary>
/// Options for skip indexes on doc values.
/// </summary>
public enum DocValuesSkipIndexType
{
    /// <summary>
    /// No skip index should be created.
    /// </summary>
    NONE,
    /// <summary>
    /// Record range of values. This is suitable for <see cref="DocValuesType.NUMERIC"/>, <see cref="DocValuesType.SORTED_NUMERIC"/>, <see cref="DocValuesType.SORTED"/> and <see cref="DocValuesType.SORTED_SET"/> doc values, and will record the min/max values per range of doc IDs.
    /// </summary>
    RANGE
}

public static class DocValuesSkipIndexTypeUtils
{
    public static bool IsCompatibleWith(this DocValuesSkipIndexType type, DocValuesType dvType)
    {
        switch (type)
        {
            case DocValuesSkipIndexType.NONE:
                return true;
            case DocValuesSkipIndexType.RANGE:
                return dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED_NUMERIC || dvType == DocValuesType.SORTED || dvType == DocValuesType.SORTED_SET;
            default:
                throw new NotImplementedException();
        }
    }
}
