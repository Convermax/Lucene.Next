using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Codecs;
public abstract class KnnVectorsReader : IDisposable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnVectorsReader()
    {
    }

    /// <summary>
    /// Checks consistency of this reader.
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// If this reader wraps another for {@code field}, return the underlying reader, else return
    /// {@code this}
    /// </summary>
    public virtual KnnVectorsReader UnwrapReaderForField(string field)
    {
        return this;
    }

    /// <summary>
    /// Returns the {@link FloatVectorValues} for the given {@code field}. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its {@link FieldInfo}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract FloatVectorValues GetFloatVectorValues(string field);

    /// <summary>
    /// Returns the {@link FloatVectorValues} for the given {@code field}, to be read with the given
    /// access pattern, such as {@link DataAccessHint#SEQUENTIAL} to read all vectors in order.
    ///
    /// <p>The default implementation ignores {@code access}.
    /// </summary>
    public virtual FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return GetFloatVectorValues(field);
    }

    /// <summary>
    /// Returns the {@link ByteVectorValues} for the given {@code field}. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its {@link FieldInfo}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract ByteVectorValues GetByteVectorValues(string field);

    /// <summary>
    /// Returns the {@link Float16VectorValues} for the given {@code field}. The behavior is undefined
    /// if the given field doesn't have KNN vectors enabled on its {@link FieldInfo}. The return value
    /// is never {@code null}.
    /// </summary>
    public abstract Float16VectorValues GetFloat16VectorValues(string field);

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// 
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);
    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// 
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    ///
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    ///
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    ///
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    /// if they are all allowed to match.</param>
    public abstract void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called {@link #getMergeInstance()}.
    /// 
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual KnnVectorsReader GetMergeInstance()
    {
        return this;
    }

    /// <summary>
    /// Optional: reset or close merge resources used in the reader
    /// 
    /// <p>The default implementation is empty
    /// </summary>
    public virtual void FinishMerge()
    {
    }

    /// <summary>
    /// Returns the number of indexed vectors for the given field in this segment.
    ///
    /// <p>This has the same meaning as {@code get*VectorValues(field).size()}: the number of vector
    /// ordinals stored for {@code fieldInfo} in this segment.
    ///
    /// <p>Standard vector formats read this from segment metadata without opening vector values. The
    /// default implementation opens vector values as a fallback; callers that need to avoid that I/O
    /// should use a reader that overrides this method.
    ///
    /// <p>Opening vector values may read index data from storage and prefetch into memory, especially
    /// for sparse fields. That cost is why this metadata-only path exists, analogous to how doc values
    /// expose counts through {@link org.apache.lucene.index.DocValuesSkipper#docCount()} rather than
    /// iterating values.
    /// </summary>
    /// <param name = "fieldInfo">the fieldInfo</param>
    /// <returns>the number of indexed vectors for the field</returns>
    /// <exception cref = "IllegalArgumentException">if the field is not vector-indexed in this segment</exception>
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
    /// Returns the desired size of off-heap memory for the given field. This size can be used to help
    /// determine the memory requirements for optimal search performance, which can be greatly affected
    /// by page faults when not enough memory is available.
    /// 
    /// <p>For reporting purposes, the size of the off-heap index structures is broken down by their
    /// file extension, which provides a logical categorization of their purpose, e.g. the {@code
    /// Lucene99HnswVectorsFormat} stores the HNSW graph neighbours lists in a file with the "vex"
    /// extension.
    /// 
    /// <p>The long value is the size in bytes of the off-heap space needed if the associated index
    /// structure were to be fully loaded in memory. While somewhat analogous to {@link
    /// Accountable#ramBytesUsed()} (which reports actual on-heap memory usage), the sizes reported by
    /// this method are not actual usage but rather the amount of available memory needed to fully load
    /// the index into memory, rather than an actual RAM usage requirement.
    /// 
    /// <p>To determine the total desired off-heap memory size for the given field:
    /// 
    /// <pre>{@code
    /// getOffHeapByteSize(field).values().stream().mapToLong(Long::longValue).sum();
    /// }</pre>
    /// 
    /// <p>The default implementation returns an empty map.
    /// </summary>
    /// <param name = "fieldInfo">the fieldInfo</param>
    /// <returns>a map of the desired off-heap memory requirements by category</returns>
    /// <remarks>@lucene.experimental</remarks>
    public virtual Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        return Map.Of<string, long>();
    }

    /// <summary>
    /// Merges the maps returned by {@link #getOffHeapByteSize(FieldInfo)}.
    /// 
    /// <p>This method is a convenience for aggregating the desired off-heap memory requirements for
    /// several fields. The keys in the returned map are a union of the keys in the given maps. Entries
    /// with the same key are summed.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public static Dictionary<string, long> MergeOffHeapByteSizeMaps(Dictionary<string, long> map1, Dictionary<string, long> map2)
    {
        return Stream< Dictionary<string, long>>.Of(map1, map2).FlatMap(((map) => map.EntrySet().Stream())).Collect(Collectors.ToMap< KeyValuePair<string, long>, string, long>(v=>v.Key, v=>v.Value, (a,b) => a+b));
    }

    public abstract void Dispose();
}