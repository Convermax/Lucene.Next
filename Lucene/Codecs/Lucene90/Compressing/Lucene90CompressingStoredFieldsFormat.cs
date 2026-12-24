using Lucene.Store;
using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// <para>
/// A <see cref="Lucene.Codecs.StoredFieldsFormat"/> that compresses documents in chunks in order to improve the
/// compression ratio.
/// </para>
/// <para>
/// For a chunk size of &lt;var&gt;chunkSize&lt;/var&gt; bytes, this <see cref="Lucene.Codecs.StoredFieldsFormat"/> does not
/// support documents larger than (<c>2&lt;sup&gt;31&lt;/sup&gt; - chunkSize</c>) bytes.
/// </para>
/// <para>
/// For optimal performance, you should use a <see cref="MergePolicy"/> that returns segments that have
/// the biggest byte size first.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene90CompressingStoredFieldsFormat : StoredFieldsFormat
{
    private readonly string formatName;
    private readonly string segmentSuffix;
    private readonly CompressionMode compressionMode;
    private readonly int chunkSize;
    private readonly int maxDocsPerChunk;
    private readonly int blockShift;
    /// <summary>
    /// Create a new <see cref="Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsFormat"/> with an empty segment suffix.
    /// </summary>
    /// <seealso cref="Lucene90CompressingStoredFieldsFormat(string, string, CompressionMode, int, int, int)"/>
    public Lucene90CompressingStoredFieldsFormat(string formatName, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift) : this(formatName, "", compressionMode, chunkSize, maxDocsPerChunk, blockShift)
    {
    }

    /// <summary>
    /// <para>
    /// Create a new <see cref="Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsFormat"/>.
    /// </para>
    /// <para>
    /// <c>formatName</c> is the name of the format. This name will be used in the file
    /// formats to perform <see cref="Lucene.Codecs.CodecUtil.CheckIndexHeader">codec header checks</see>.
    /// </para>
    /// <para>
    /// <c>segmentSuffix</c> is the segment suffix. This suffix is added to the result file
    /// name only if it's not the empty string.
    /// </para>
    /// <para>
    /// The <c>compressionMode</c> parameter allows you to choose between compression
    /// algorithms that have various compression and decompression speeds so that you can pick the one
    /// that best fits your indexing and searching throughput. You should never instantiate two <see cref="Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsFormat"/>s that have the same name but different <see cref="CompressionMode"/>s.
    /// </para>
    /// <para>
    /// <c>chunkSize</c> is the minimum byte size of a chunk of documents. A value of <c>1</c> can make sense if there is redundancy across fields. <c>maxDocsPerChunk</c> is an
    /// upperbound on how many docs may be stored in a single chunk. This is to bound the cpu costs for
    /// highly compressible data.
    /// </para>
    /// <para>
    /// Higher values of <c>chunkSize</c> should improve the compression ratio but will
    /// require more memory at indexing time and might make document loading a little slower (depending
    /// on the size of your OS cache compared to the size of your index).
    /// </para>
    /// </summary>
    /// <param name="formatName">the name of the <see cref="Lucene.Codecs.StoredFieldsFormat"/></param>
    /// <param name="compressionMode">the <see cref="CompressionMode"/> to use</param>
    /// <param name="chunkSize">the minimum number of bytes of a single chunk of stored documents</param>
    /// <param name="maxDocsPerChunk">the maximum number of documents in a single chunk</param>
    /// <param name="blockShift">the log in base 2 of number of chunks to store in an index block</param>
    /// <seealso cref="CompressionMode"/>
    public Lucene90CompressingStoredFieldsFormat(string formatName, string segmentSuffix, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift)
    {
        this.formatName = formatName;
        this.segmentSuffix = segmentSuffix;
        this.compressionMode = compressionMode;
        if (chunkSize < 1)
        {
            throw new ArgumentException("chunkSize must be >= 1");
        }

        this.chunkSize = chunkSize;
        if (maxDocsPerChunk < 1)
        {
            throw new ArgumentException("maxDocsPerChunk must be >= 1");
        }

        this.maxDocsPerChunk = maxDocsPerChunk;
        if (blockShift < DirectMonotonicWriter.MIN_BLOCK_SHIFT || blockShift > DirectMonotonicWriter.MAX_BLOCK_SHIFT)
        {
            throw new ArgumentException("blockSize must be in " + DirectMonotonicWriter.MIN_BLOCK_SHIFT + "-" + DirectMonotonicWriter.MAX_BLOCK_SHIFT + ", got " + blockShift);
        }

        this.blockShift = blockShift;
    }

    public override StoredFieldsReader FieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context)
    {
        return new Lucene90CompressingStoredFieldsReader(directory, si, segmentSuffix, fn, context, formatName, compressionMode);
    }

    public override StoredFieldsWriter FieldsWriter(Directory directory, SegmentInfo si, IOContext context)
    {
        return new Lucene90CompressingStoredFieldsWriter(directory, si, segmentSuffix, context, formatName, compressionMode, chunkSize, maxDocsPerChunk, blockShift);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(compressionMode=" + compressionMode + ", chunkSize=" + chunkSize + ", maxDocsPerChunk=" + maxDocsPerChunk + ", blockShift=" + blockShift + ")";
    }
}
