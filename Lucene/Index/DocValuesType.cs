namespace Lucene.Index;

/// <summary>
/// DocValues types. Note that DocValues is strongly typed, so a field cannot have different types
/// across different documents.
/// </summary>
public enum DocValuesType
{
    /// <summary>
    /// No doc values for this field.
    /// </summary>
    None,
    /// <summary>
    /// A per-document Number
    /// </summary>
    Numeric,
    /// <summary>
    /// A per-document byte[]. Values may be larger than 32766 bytes, but different codecs may enforce
    /// their own limits.
    /// </summary>
    Binary,
    /// <summary>
    /// A pre-sorted byte[]. Fields with this type only store distinct byte values and store an
    /// additional offset pointer per document to dereference the shared byte[]. The stored byte[] is
    /// presorted and allows access via document id, ordinal and by-value. Values must be <c>&lt;= 32766</c> bytes.
    /// </summary>
    Sorted,
    /// <summary>
    /// A pre-sorted Number[]. Fields with this type store numeric values in sorted order according to
    /// <c>long.Compare(long, long)</c>.
    /// </summary>
    SortedNumeric,
    /// <summary>
    /// A pre-sorted Set&lt;byte[]&gt;. Fields with this type only store distinct byte values and store
    /// additional offset pointers per document to dereference the shared byte[]s. The stored byte[] is
    /// presorted and allows access via document id, ordinal and by-value. Values must be <c>&lt;= 32766</c> bytes.
    /// </summary>
    SortedSet
    // --------------------
    // TODO enum body members
    // // pkg-private for use in FieldInfo
    // final boolean supportsSkipIndex;
    // DocValuesType(boolean supportsSkipIndex) {
    //     this.supportsSkipIndex = supportsSkipIndex;
    // }
    // --------------------
}

public static class DocValuesTypeUtils
{
    static Dictionary<DocValuesType, bool> IndexMap = new Dictionary<DocValuesType, bool>
    {
        { DocValuesType.None, false },
        { DocValuesType.Numeric, true },
        { DocValuesType.Binary, false },
        { DocValuesType.Sorted, true },
        { DocValuesType.SortedNumeric, true },
        {  DocValuesType.SortedSet, true }
    };

    public static bool SupportsSkipIndex(this DocValuesType type)
    {
        return IndexMap[type];
    }
}
