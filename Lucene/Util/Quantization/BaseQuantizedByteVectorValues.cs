using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Util.Quantization;

/// <summary>
/// A version of <see cref="ByteVectorValues"/> for Scalar quantization scores.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class BaseQuantizedByteVectorValues : ByteVectorValues, IHasIndexSlice
{
    /// <summary>
    /// Return a <see cref="IVectorScorer"/> for the given query vector.
    /// </summary>
    /// <param name="query">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    public virtual IVectorScorer Scorer(float[] query)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Return a <see cref="IVectorScorer"/> for the given fp16 query vector.
    /// </summary>
    /// <param name="query">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    public virtual IVectorScorer Scorer(short[] query)
    {
        throw new NotSupportedException();
    }

    public virtual IndexInput GetSlice()
    {
        return null;
    }
}
