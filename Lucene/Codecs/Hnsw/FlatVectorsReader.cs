using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// <para>
/// Reads vectors from an index. When searching this reader, it iterates every vector in the index
/// and scores them
/// </para>
/// <para>
/// This class is useful when:
/// </para>
/// <list type="bullet">
/// <item><description>the number of vectors is small</description></item>
/// <item><description>when used along side some additional indexing structure that can be used to better search
///       the vectors (like HNSW).</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FlatVectorsReader : KnnVectorsReader, Accountable
{
    /// <summary>
    /// Returns a <see cref="FlatVectorsScorer"/> for the given field.
    /// </summary>
    /// <param name="field">the field to search</param>
    public abstract FlatVectorsScorer GetFlatVectorScorer(string field);
    public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
    }

    public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        // don't scan stored field data. If we didn't index it, produce no search results
    }

    /// <summary>
    /// Returns a <see cref="RandomVectorScorer"/> for the given field and target vector.
    /// </summary>
    /// <param name="field">the field to search</param>
    /// <param name="target">the target vector</param>
    /// <returns>a <see cref="RandomVectorScorer"/> for the given field and target vector.</returns>
    /// <exception cref="IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, float[] target);
    /// <summary>
    /// Returns a <see cref="RandomVectorScorer"/> for the given field and target vector.
    /// </summary>
    /// <param name="field">the field to search</param>
    /// <param name="target">the target vector</param>
    /// <returns>a <see cref="RandomVectorScorer"/> for the given field and target vector.</returns>
    /// <exception cref="IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, byte[] target);
    /// <summary>
    /// Returns a <see cref="RandomVectorScorer"/> for the given field and target vector.
    /// </summary>
    /// <param name="field">the field to search</param>
    /// <param name="target">the target vector</param>
    /// <returns>a <see cref="RandomVectorScorer"/> for the given field and target vector.</returns>
    /// <exception cref="IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, short[] target);

    /// <summary>
    /// <para>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called <see cref="GetMergeInstance()"/>.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public override FlatVectorsReader GetMergeInstance()
    {
        return this;
    }

    public abstract long RamBytesUsed();
}
