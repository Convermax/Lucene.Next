using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs;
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
    /// against large data files.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public abstract void CheckIntegrity();
    /// <summary>
    /// Returns the {@link FloatVectorValues} for the given {@code field}. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its {@link FieldInfo}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract FloatVectorValues GetFloatVectorValues(string field);
    /// <summary>
    /// Returns the {@link ByteVectorValues} for the given {@code field}. The behavior is undefined if
    /// the given field doesn't have KNN vectors enabled on its {@link FieldInfo}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract ByteVectorValues GetByteVectorValues(string field);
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
    /// FieldInfo}. The return value is never {@code null}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs);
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
    /// FieldInfo}. The return value is never {@code null}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">a KnnResults collector and relevant settings for gathering vector results</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    public abstract void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs);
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

    public abstract void Dispose();
}