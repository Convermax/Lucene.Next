using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

public abstract class FlatVectorsReader : KnnVectorsReader, Accountable
{
    /// <summary>
    /// Returns a {@link FlatVectorsScorer} for the given field.
    /// </summary>
    /// <param name = "field">the field to search</param>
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
    /// Returns a {@link RandomVectorScorer} for the given field and target vector.
    /// </summary>
    /// <param name = "field">the field to search</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, float[] target);
    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given field and target vector.
    /// </summary>
    /// <param name = "field">the field to search</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, byte[] target);
    /// <summary>
    /// Returns a {@link RandomVectorScorer} for the given field and target vector.
    /// </summary>
    /// <param name = "field">the field to search</param>
    /// <param name = "target">the target vector</param>
    /// <returns>a {@link RandomVectorScorer} for the given field and target vector.</returns>
    /// <exception cref = "IOException">if an I/O error occurs when reading from the index.</exception>
    public abstract RandomVectorScorer GetRandomVectorScorer(string field, short[] target);

    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called {@link #getMergeInstance()}.
    ///
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public override FlatVectorsReader GetMergeInstance()
    {
        return this;
    }

    public abstract long RamBytesUsed();
}
