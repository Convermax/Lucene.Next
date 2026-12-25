using Lucene.Index;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Codecs;

/// <summary>
/// Reads vectors from an index.
/// </summary>
public abstract class KnnVectorsReader : IDisposable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnVectorsReader()
    {
    }

    /// <summary>
    /// <para>
    /// Checks consistency of this reader.
    /// </para>
    /// <para>
    /// Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A <c>OneMerge</c> can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </para>
    /// </summary>
    /// <param name="merge">the merge to check for abort, or <c>null</c> for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// If this reader wraps another for <c>field</c>, return the underlying reader, else return
    /// <c>this</c>
    /// </summary>
    public virtual KnnVectorsReader UnwrapReaderForField(string field)
    {
        return this;
    }

    /// <summary>
    /// Returns the <see cref="FloatVectorValues"/> for the given <c>field</c>. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value is
    /// never <c>null</c>.
    /// </summary>
    public abstract FloatVectorValues GetFloatVectorValues(string field);

    /// <summary>
    /// <para>
    /// Returns the <see cref="FloatVectorValues"/> for the given <c>field</c>, to be read with the given
    /// access pattern, such as <c>DataAccessHint.SEQUENTIAL</c> to read all vectors in order.
    /// </para>
    /// <para>
    /// The default implementation ignores <c>access</c>.
    /// </para>
    /// </summary>
    public virtual FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return GetFloatVectorValues(field);
    }

    /// <summary>
    /// Returns the <see cref="ByteVectorValues"/> for the given <c>field</c>. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value is
    /// never <c>null</c>.
    /// </summary>
    public abstract ByteVectorValues GetByteVectorValues(string field);

    /// <summary>
    /// Returns the <see cref="Float16VectorValues"/> for the given <c>field</c>. The behavior is undefined
    /// if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value
    /// is never <c>null</c>.
    /// </summary>
    public abstract Float16VectorValues GetFloat16VectorValues(string field);

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name="acceptDocs"><see cref="Lucene.Util.IBits"/> that represents the allowed documents to match, or <c>null</c>
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);
    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name="acceptDocs"><see cref="Lucene.Util.IBits"/> that represents the allowed documents to match, or <c>null</c>
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name="acceptDocs"><see cref="Lucene.Util.IBits"/> that represents the allowed documents to match, or <c>null</c>
    /// if they are all allowed to match.</param>
    public abstract void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// <para>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called <see cref="GetMergeInstance()"/>.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual KnnVectorsReader GetMergeInstance()
    {
        return this;
    }

    /// <summary>
    /// <para>
    /// Optional: reset or close merge resources used in the reader
    /// </para>
    /// <para>
    /// The default implementation is empty
    /// </para>
    /// </summary>
    public virtual void FinishMerge()
    {
    }

    /// <summary>
    /// <para>
    /// Returns the number of indexed vectors for the given field in this segment.
    /// </para>
    /// <para>
    /// This has the same meaning as <c>get*VectorValues(field).size()</c>: the number of vector
    /// ordinals stored for <c>fieldInfo</c> in this segment.
    /// </para>
    /// <para>
    /// Standard vector formats read this from segment metadata without opening vector values. The
    /// default implementation opens vector values as a fallback; callers that need to avoid that I/O
    /// should use a reader that overrides this method.
    /// </para>
    /// <para>
    /// Opening vector values may read index data from storage and prefetch into memory, especially
    /// for sparse fields. That cost is why this metadata-only path exists, analogous to how doc values
    /// expose counts through <c>Lucene.Index.DocValuesSkipper.DocCount()</c> rather than
    /// iterating values.
    /// </para>
    /// </summary>
    /// <param name="fieldInfo">the fieldInfo</param>
    /// <returns>the number of indexed vectors for the field</returns>
    /// <exception cref="ArgumentException">if the field is not vector-indexed in this segment</exception>
    public virtual int GetVectorCount(FieldInfo fieldInfo)
    {
        if (fieldInfo.GetVectorDimension() <= 0)
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" not found");
        }

        return fieldInfo.GetVectorEncoding() switch
        {
            VectorEncoding.FLOAT32 => GetFloatVectorValues(fieldInfo.name).Size(),
            VectorEncoding.BYTE => GetByteVectorValues(fieldInfo.name).Size(),
            VectorEncoding.FLOAT16 => GetFloat16VectorValues(fieldInfo.name).Size()
        };
    }

    /// <summary>
    /// <para>
    /// Returns the desired size of off-heap memory for the given field. This size can be used to help
    /// determine the memory requirements for optimal search performance, which can be greatly affected
    /// by page faults when not enough memory is available.
    /// </para>
    /// <para>
    /// For reporting purposes, the size of the off-heap index structures is broken down by their
    /// file extension, which provides a logical categorization of their purpose, e.g. the <c>Lucene99HnswVectorsFormat</c> stores the HNSW graph neighbours lists in a file with the "vex"
    /// extension.
    /// </para>
    /// <para>
    /// The long value is the size in bytes of the off-heap space needed if the associated index
    /// structure were to be fully loaded in memory. While somewhat analogous to <c>Accountable.RamBytesUsed()</c> (which reports actual on-heap memory usage), the sizes reported by
    /// this method are not actual usage but rather the amount of available memory needed to fully load
    /// the index into memory, rather than an actual RAM usage requirement.
    /// </para>
    /// <para>
    /// To determine the total desired off-heap memory size for the given field:
    /// </para>
    /// <code>
    /// getOffHeapByteSize(field).values().stream().mapToLong(Long::longValue).sum();
    /// </code>
    /// <para>
    /// The default implementation returns an empty map.
    /// </para>
    /// </summary>
    /// <param name="fieldInfo">the fieldInfo</param>
    /// <returns>a map of the desired off-heap memory requirements by category</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        return Map.Of<string, long>();
    }

    /// <summary>
    /// <para>
    /// Merges the maps returned by <see cref="GetOffHeapByteSize(FieldInfo)"/>.
    /// </para>
    /// <para>
    /// This method is a convenience for aggregating the desired off-heap memory requirements for
    /// several fields. The keys in the returned map are a union of the keys in the given maps. Entries
    /// with the same key are summed.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static Dictionary<string, long> MergeOffHeapByteSizeMaps(Dictionary<string, long> map1, Dictionary<string, long> map2)
    {
        return Stream<Dictionary<string, long>>.Of(map1, map2).FlatMap((map) => map.EntrySet().Stream()).Collect(Collectors.ToMap<KeyValuePair<string, long>, string, long>(v => v.Key, v => v.Value, (a, b) => a + b));
    }

    public abstract void Dispose();
}
