using Lucene.Store;
using Lucene.Codecs.Compressing;
using Lucene.Index;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// A <see cref="Lucene.Codecs.TermVectorsFormat"/> that compresses chunks of documents together in order to improve the
/// compression ratio.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene90CompressingTermVectorsFormat : TermVectorsFormat
{
    private readonly string formatName;
    private readonly string segmentSuffix;
    private readonly CompressionMode compressionMode;
    private readonly int chunkSize;
    private readonly int blockSize;
    private readonly int maxDocsPerChunk;
    /// <summary>
    /// <para>
    /// Create a new <see cref="Lucene90CompressingTermVectorsFormat"/>.
    /// </para>
    /// <para>
    /// <c>formatName</c> is the name of the format. This name will be used in the file
    /// formats to perform <see cref="Lucene.Codecs.CodecUtil.CheckIndexHeader">codec header checks</see>.
    /// </para>
    /// <para>
    /// The <c>compressionMode</c> parameter allows you to choose between compression
    /// algorithms that have various compression and decompression speeds so that you can pick the one
    /// that best fits your indexing and searching throughput. You should never instantiate two <see cref="Lucene90CompressingTermVectorsFormat"/>s that have the same name but different <see cref="CompressionMode"/>s.
    /// </para>
    /// <para>
    /// <c>chunkSize</c> is the minimum byte size of a chunk of documents. Higher values of
    /// <c>chunkSize</c> should improve the compression ratio but will require more memory at
    /// indexing time and might make document loading a little slower (depending on the size of your OS
    /// cache compared to the size of your index).
    /// </para>
    /// </summary>
    /// <param name="formatName">the name of the <see cref="Lucene.Codecs.StoredFieldsFormat"/></param>
    /// <param name="segmentSuffix">a suffix to append to files created by this format</param>
    /// <param name="compressionMode">the <see cref="CompressionMode"/> to use</param>
    /// <param name="chunkSize">the minimum number of bytes of a single chunk of stored documents</param>
    /// <param name="maxDocsPerChunk">the maximum number of documents in a single chunk</param>
    /// <param name="blockSize">the number of chunks to store in an index block.</param>
    /// <seealso cref="CompressionMode"/>
    public Lucene90CompressingTermVectorsFormat(string formatName, string segmentSuffix, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockSize)
    {
        this.formatName = formatName;
        this.segmentSuffix = segmentSuffix;
        this.compressionMode = compressionMode;
        if (chunkSize < 1)
        {
            throw new ArgumentException("chunkSize must be >= 1");
        }

        this.chunkSize = chunkSize;
        this.maxDocsPerChunk = maxDocsPerChunk;
        if (blockSize < 1)
        {
            throw new ArgumentException("blockSize must be >= 1");
        }

        this.blockSize = blockSize;
    }

    public override TermVectorsReader GetVectorsReader(Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, IOContext context)
    {
        return new Lucene90CompressingTermVectorsReader(directory, segmentInfo, segmentSuffix, fieldInfos, context, formatName, compressionMode);
    }

    public override TermVectorsWriter GetVectorsWriter(Directory directory, SegmentInfo segmentInfo, IOContext context)
    {
        return new Lucene90CompressingTermVectorsWriter(directory, segmentInfo, segmentSuffix, context, formatName, compressionMode, chunkSize, maxDocsPerChunk, blockSize);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(compressionMode=" + compressionMode + ", chunkSize=" + chunkSize + ", maxDocsPerChunk=" + maxDocsPerChunk + ", blockSize=" + blockSize + ")";
    }
}
