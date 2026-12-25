using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Vectors' writer for a field that allows additional indexing logic to be implemented by the caller
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FlatVectorsWriter : KnnVectorsWriter
{
    /// <summary>
    /// Scorer for flat vectors
    /// </summary>
    protected readonly IFlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsWriter(IFlatVectorsScorer vectorsScorer)
    {
        this.vectorsScorer = vectorsScorer;
    }

    /// <returns>the <see cref="IFlatVectorsScorer"/> for this reader.</returns>
    public virtual IFlatVectorsScorer GetFlatVectorScorer()
    {
        return vectorsScorer;
    }

    /// <summary>
    /// Add a new field for indexing
    /// </summary>
    /// <param name = "fieldInfo">fieldInfo of the field to add</param>
    /// <returns>a writer for the field</returns>
    /// <exception cref = "IOException">if an I/O error occurs when adding the field</exception>
    public abstract override IFlatFieldVectorsWriter AddField(FieldInfo fieldInfo);
    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState);
        return null;
    }

    public abstract void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState);

    /// <summary>
    /// <para>
    /// Merges one field and, while writing the merged vectors, optionally prepares what a merge scorer
    /// needs, so that the merged float vectors need not be read back.
    /// </para>
    /// <para>
    /// A wrapping writer should forward this method along with <see cref="MergeOneFlatVectorField"/>.
    /// Forwarding only the latter stays correct, but the wrapped writer then prepares nothing.
    /// Forwarding helps only when the wrapping format's reader unwraps to the wrapped writer's own
    /// reader over the merged segment. Otherwise <c>MergeScorerData.ScorerSupplier</c> rejects the
    /// prepared data and the merge uses its fallback.
    /// </para>
    /// </summary>
    /// <param name="fieldInfo">field to merge</param>
    /// <param name="mergeState">merge state</param>
    /// <param name="needsMergeScorer">whether to prepare scorer data for a vector count. The writer applies
    /// this predicate to the number of live vectors written after deletions, so it does not
    /// prepare data for a merged field that is too small to build a graph.</param>
    /// <returns>prepared data that the caller must close, or <c>null</c> if none was prepared, which
    /// is what the default implementation returns and what any writer returns for a field it
    /// cannot prepare for. The caller then builds the scorer itself.</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual IMergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState);
        return null;
    }

    /// <summary>
    /// Data prepared while merging a field for scoring its merged vectors. The caller must close it
    /// whether or not it obtains a supplier; closing releases only what <c>ScorerSupplier</c> did
    /// not hand over. A single merge thread uses each instance, so implementations need not be
    /// thread-safe.
    /// </summary>
    public interface IMergeScorerData : IDisposable
    {
        /// <summary>
        /// <para>
        /// Creates a scorer supplier for <c>mergedReader</c>. The caller must close the supplier to
        /// release the prepared data.
        /// </para>
        /// <para>
        /// The reader is matched to the preparing writer's own reader by type after <c>Lucene.Codecs.KnnVectorsReader.UnwrapReaderForField</c>, so a wrapper is served only
        /// if it overrides that method to return the wrapped reader, which it may do only if it keeps
        /// that reader's ordinals; any other reader is rejected.
        /// </para>
        /// <para>
        /// This method may be called at most once, after the preparing writer is finished and closed
        /// and <c>mergedReader</c> is open on the segment it wrote. A second call, or a call after
        /// <c>Dispose</c>, throws <see cref="InvalidOperationException"/>.
        /// </para>
        /// </summary>
        /// <param name="mergedReader">a reader over the segment the writer wrote</param>
        /// <returns>a scorer supplier over the merged vectors, or <c>null</c> if this data cannot serve
        /// that reader</returns>
        /// <exception cref="IOException">if an I/O error occurs</exception>
        ICloseableRandomVectorScorerSupplier ScorerSupplier(FlatVectorsReader mergedReader);
    }
}
