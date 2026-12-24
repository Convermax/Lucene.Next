using Lucene.Codecs.Compressing;

namespace Lucene.Tests.Codecs.Compressing;

public class HighCompressionCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public HighCompressionCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockShift) : base("HighCompressionCompressingStoredFieldsData", withSegmentSuffix ? "HighCompressionCompressingStoredFields" : "", CompressionMode.HIGH_COMPRESSION, chunkSize, maxDocsPerChunk, blockShift)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public HighCompressionCompressingCodec() : this(61440, 512, false, 10)
    {
    }
}
