using Lucene.Codecs.Lucene90;

namespace Lucene.Tests.Codecs.Compressing;

public class LZ4WithPresetCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public LZ4WithPresetCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("LZ4WithPresetCompressingStoredFieldsData", withSegmentSuffix ? "DeflateWithPresetCompressingStoredFields" : "", new LZ4WithPresetDictCompressionMode(), chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// No-arg constructor.
    /// </summary>
    public LZ4WithPresetCompressingCodec() : this(1 << 18, 512, false, 10)
    {
    }
}
