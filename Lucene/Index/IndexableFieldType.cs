namespace Lucene.Index;

/// <summary>
/// Describes the properties of a field.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IIndexableFieldType
{
    /// <summary>
    /// True if the field's value should be stored
    /// </summary>
    bool IsStored { get; }

    // TODO: shouldn't we remove this?  Whether/how a field is
    // tokenized is an impl detail under Field?
    /// <summary>
    /// <para>
    /// True if this field's value should be analyzed by the <see cref="Lucene.Analysis.Analyzer"/>.
    /// </para>
    /// <para>
    /// This has no effect if <c>IndexOptions()</c> returns IndexOptions.NONE.
    /// </para>
    /// </summary>
    bool IsTokenized { get; }

    /// <summary>
    /// <para>
    /// True if this field's indexed form should be also stored into term vectors.
    /// </para>
    /// <para>
    /// This builds a miniature inverted-index for this field which can be accessed in a
    /// document-oriented way from <see cref="TermVectors.Get(int, string)"/>.
    /// </para>
    /// <para>
    /// This option is illegal if <c>IndexOptions()</c> returns IndexOptions.NONE.
    /// </para>
    /// </summary>
    bool StoreTermVectors { get; }

    /// <summary>
    /// <para>
    /// True if this field's token character offsets should also be stored into term vectors.
    /// </para>
    /// <para>
    /// This option is illegal if term vectors are not enabled for the field (<c>StoreTermVectors()</c> is false)
    /// </para>
    /// </summary>
    bool StoreTermVectorOffsets { get; }
    /// <summary>
    /// <para>
    /// True if this field's token positions should also be stored into the term vectors.
    /// </para>
    /// <para>
    /// This option is illegal if term vectors are not enabled for the field (<c>StoreTermVectors()</c> is false).
    /// </para>
    /// </summary>
    bool StoreTermVectorPositions { get; }

    /// <summary>
    /// <para>
    /// True if this field's token payloads should also be stored into the term vectors.
    /// </para>
    /// <para>
    /// This option is illegal if term vector positions are not enabled for the field (<c>StoreTermVectors()</c> is false).
    /// </para>
    /// </summary>
    bool StoreTermVectorPayloads { get; }
    /// <summary>
    /// <para>
    /// True if normalization values should be omitted for the field.
    /// </para>
    /// <para>
    /// This saves memory, but at the expense of scoring quality (length normalization will be
    /// disabled), and if you omit norms, you cannot use index-time boosts.
    /// </para>
    /// </summary>
    bool OmitNorms { get; }

    /// <summary>
    /// <see cref="IndexOptions"/>, describing what should be recorded into the inverted index
    /// </summary>
    IndexOptions IndexOptions { get; }

    /// <summary>
    /// DocValues <see cref="DocValuesType"/>: how the field's value will be indexed into docValues.
    /// </summary>
    DocValuesType DocValuesType { get; }
    /// <summary>
    /// Whether a skip index for doc values should be created on this field.
    /// </summary>
    DocValuesSkipIndexType DocValuesSkipIndexType { get; }
    /// <summary>
    /// If this is positive (representing the number of point dimensions), the field is indexed as a
    /// point.
    /// </summary>
    int PointDimensionCount { get; }
    /// <summary>
    /// The number of dimensions used for the index key
    /// </summary>
    int PointIndexDimensionCount { get; }
    /// <summary>
    /// The number of bytes in each dimension's values.
    /// </summary>
    int PointNumBytes { get; }
    /// <summary>
    /// The number of dimensions of the field's vector value
    /// </summary>
    int VectorDimension { get; }
    /// <summary>
    /// The <see cref="VectorEncoding"/> of the field's vector value
    /// </summary>
    VectorEncoding VectorEncoding { get; }
    /// <summary>
    /// The <see cref="VectorSimilarityFunction"/> of the field's vector value
    /// </summary>
    VectorSimilarityFunction VectorSimilarityFunction { get; }
    /// <summary>
    /// <para>
    /// Attributes for the field type.
    /// </para>
    /// <para>
    /// Attributes are not thread-safe, user must not add attributes while other threads are
    /// indexing documents with this field type.
    /// </para>
    /// </summary>
    /// <returns>Map</returns>
    Dictionary<string, string> Attributes { get; }
}
