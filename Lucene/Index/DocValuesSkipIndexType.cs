namespace Lucene.Index;
public enum DocValuesSkipIndexType
{
    NONE,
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
