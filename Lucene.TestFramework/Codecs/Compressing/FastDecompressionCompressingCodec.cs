using Lucene.Codecs.Compressing;

namespace Lucene.Tests.Codecs.Compressing;

public class FastDecompressionCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public FastDecompressionCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("FastDecompressionCompressingStoredFieldsData", withSegmentSuffix ? "FastDecompressionCompressingStoredFields" : "", CompressionMode.FAST_DECOMPRESSION, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public FastDecompressionCompressingCodec() : this(1 << 14, 256, false, 10)
    {
    }
}
