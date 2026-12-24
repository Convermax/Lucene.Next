using Lucene.Internal.Vectorization;
using Lucene.Store;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Wrapper around an <see cref="IndexInput"/> and a <see cref="ForUtil"/> that optionally optimizes decoding
/// using vectorization. This class mostly exists to enable benchmarking the decoding logic of
/// postings since it internally calls code that may only be called from the lucene-core JAR.
/// </summary>
public sealed class PostingIndexInput
{
    private static readonly VectorizationProvider VECTORIZATION_PROVIDER = VectorizationProvider.GetInstance();
    public readonly ForUtil forUtil;
    private readonly PostingDecodingUtil postingDecodingUtil;
    public PostingIndexInput(IndexInput @in, ForUtil forUtil)
    {
        this.forUtil = forUtil;
        this.postingDecodingUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
    }

    /// <summary>
    /// Decode 256 integers stored on <c>bitsPerValues</c> bits per value into <c>ints</c>.
    /// </summary>
    public void Decode(int bitsPerValue, int[] ints)
    {
        forUtil.Decode(bitsPerValue, postingDecodingUtil, ints);
    }
}
