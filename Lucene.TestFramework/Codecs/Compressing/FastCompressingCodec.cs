using Lucene.Codecs.Compressing;

namespace Lucene.Tests.Codecs.Compressing;

public class FastCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public FastCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("FastCompressingStoredFieldsData", withSegmentSuffix ? "FastCompressingStoredFields" : "", CompressionMode.Fast, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public FastCompressingCodec() : this(1 << 14, 128, false, 10)
    {
    }
}
