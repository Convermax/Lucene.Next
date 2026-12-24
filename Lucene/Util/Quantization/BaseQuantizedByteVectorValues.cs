using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Util.Quantization;

public abstract class BaseQuantizedByteVectorValues : ByteVectorValues, HasIndexSlice
{
    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(float[] query)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Return a {@link VectorScorer} for the given fp16 query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(short[] query)
    {
        throw new NotSupportedException();
    }

    public virtual IndexInput GetSlice()
    {
        return null;
    }
}
