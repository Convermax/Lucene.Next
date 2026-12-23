using Lucene.Codecs;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Codecs.Hnsw;
public abstract class FlatVectorsWriter : KnnVectorsWriter
{
    /// <summary>
    /// Scorer for flat vectors
    /// </summary>
    protected readonly FlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsWriter(FlatVectorsScorer vectorsScorer)
    {
        this.vectorsScorer = vectorsScorer;
    }

    /// <summary>
    /// </summary>
    /// <returns>the {@link FlatVectorsScorer} for this reader.</returns>
    public virtual FlatVectorsScorer GetFlatVectorScorer()
    {
        return vectorsScorer;
    }

    /// <summary>
    /// Add a new field for indexing
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to add</param>
    /// <returns>a writer for the field</returns>
    /// <exception cref = "IOException">if an I/O error occurs when adding the field</exception>
    public abstract override FlatFieldVectorsWriter AddField(FieldInfo fieldInfo);
    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState);
        return null;
    }

    public abstract void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState);

    /// <summary>
    /// Merges one field and, while writing the merged vectors, optionally prepares what a merge scorer
    /// needs, so that the merged float vectors need not be read back.
    ///
    /// <p>A wrapping writer should forward this method along with {@link #mergeOneFlatVectorField}.
    /// Forwarding only the latter stays correct, but the wrapped writer then prepares nothing.
    /// Forwarding helps only when the wrapping format's reader unwraps to the wrapped writer's own
    /// reader over the merged segment. Otherwise {@link MergeScorerData#scorerSupplier} rejects the
    /// prepared data and the merge uses its fallback.
    /// </summary>
    /// <param name = "fieldInfo">field to merge</param>
    /// <param name = "mergeState">merge state</param>
    /// <param name = "needsMergeScorer">whether to prepare scorer data for a vector count. The writer applies
    /// this predicate to the number of live vectors written after deletions, so it does not
    /// prepare data for a merged field that is too small to build a graph.</param>
    /// <returns>prepared data that the caller must close, or {@code null} if none was prepared, which
    /// is what the default implementation returns and what any writer returns for a field it
    /// cannot prepare for. The caller then builds the scorer itself.</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public virtual MergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState);
        return null;
    }

    /// <summary>
    /// Data prepared while merging a field for scoring its merged vectors. The caller must close it
    /// whether or not it obtains a supplier; closing releases only what {@link #scorerSupplier} did
    /// not hand over. A single merge thread uses each instance, so implementations need not be
    /// thread-safe.
    /// </summary>
    public interface MergeScorerData : IDisposable
    {
        /// <summary>
        /// Creates a scorer supplier for {@code mergedReader}. The caller must close the supplier to
        /// release the prepared data.
        ///
        /// <p>The reader is matched to the preparing writer's own reader by type after {@link
        /// org.apache.lucene.codecs.KnnVectorsReader#unwrapReaderForField}, so a wrapper is served only
        /// if it overrides that method to return the wrapped reader, which it may do only if it keeps
        /// that reader's ordinals; any other reader is rejected.
        ///
        /// <p>This method may be called at most once, after the preparing writer is finished and closed
        /// and {@code mergedReader} is open on the segment it wrote. A second call, or a call after
        /// {@link #close}, throws {@link IllegalStateException}.
        /// </summary>
        /// <param name = "mergedReader">a reader over the segment the writer wrote</param>
        /// <returns>a scorer supplier over the merged vectors, or {@code null} if this data cannot serve
        /// that reader</returns>
        /// <exception cref = "IOException">if an I/O error occurs</exception>
        CloseableRandomVectorScorerSupplier ScorerSupplier(FlatVectorsReader mergedReader);
    }
}