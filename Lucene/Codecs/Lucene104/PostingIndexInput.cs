using Lucene.Internal.Vectorization;
using Lucene.Store;

namespace Lucene.Codecs.Lucene104;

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
    /// Decode 256 integers stored on {@code bitsPerValues} bits per value into {@code ints}.
    /// </summary>
    public void Decode(int bitsPerValue, int[] ints)
    {
        forUtil.Decode(bitsPerValue, postingDecodingUtil, ints);
    }
}
