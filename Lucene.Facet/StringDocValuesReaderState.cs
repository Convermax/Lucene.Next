using Lucene.Index;
using Lucene.Util.Packed;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Stores an <see cref="OrdinalMap"/> created for a specific <see cref="IndexReader"/> (<c>reader</c>) + <c>field</c>. Enables re-use of the <c>ordinalMap</c> once created since creation is costly.
/// </para>
/// <para>
/// Note: It's important that callers confirm the ordinal map is still valid for their cases.
/// Specifically, callers should confirm that the reader used to create the map (<c>reader</c>)
/// matches their use-case.
/// </para>
/// </summary>
public class StringDocValuesReaderState
{
    internal readonly IndexReader reader;
    internal readonly string field;
    internal readonly OrdinalMap ordinalMap;

    /// <summary>
    /// Construct state specific to a reader + field. This builds an <see cref="OrdinalMap"/> that can be
    /// reused for mapping segment-specific ordinals to global ordinals for the given field. Keep in
    /// mind that the state is only valid for the specified <see cref="IndexReader"/>, so opening new readers
    /// (e.g., to pickup NRT updates) requires constructing a new state instance.
    /// </summary>
    public StringDocValuesReaderState(IndexReader reader, string field)
    {
        this.reader = reader;
        this.field = field;
        ordinalMap = BuildOrdinalMap(reader, field);
    }

    private static OrdinalMap BuildOrdinalMap(IndexReader reader, string field)
    {
        IList<LeafReaderContext> leaves = reader.Leaves;
        int leafCount = leaves.Count;

        if (leafCount <= 1)
        {
            return null;
        }

        SortedSetDocValues[] docValues = new SortedSetDocValues[leafCount];
        for (int i = 0; i < leafCount; i++)
        {
            LeafReaderContext context = reader.Leaves[i];
            docValues[i] = DocValues.GetSortedSet(context.Reader, field);
        }

        IndexReader.ICacheHelper cacheHelper = reader.ReaderCacheHelper;
        IndexReader.CacheKey owner = cacheHelper == null ? null : cacheHelper.Key;

        return OrdinalMap.Build(owner, docValues, PackedInts.Default);
    }

    public override string ToString()
    {
        return "StringDocValuesReaderState(field=" + field + " reader=" + reader + ")";
    }
}
