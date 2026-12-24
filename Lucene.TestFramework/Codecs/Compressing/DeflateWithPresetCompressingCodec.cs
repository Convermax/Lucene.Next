using Lucene.Codecs.Lucene90;

namespace Lucene.Tests.Codecs.Compressing;

public class DeflateWithPresetCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public DeflateWithPresetCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("DeflateWithPresetCompressingStoredFieldsData", withSegmentSuffix ? "DeflateWithPresetCompressingStoredFields" : "", new DeflateWithPresetDictCompressionMode(), chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// No-arg constructor.
    /// </summary>
    public DeflateWithPresetCompressingCodec() : this(1 << 18, 512, false, 10)
    {
    }
}
