using Lucene.Store;
using Lucene.Codecs.Compressing;
using Lucene.Codecs.Lucene90.Compressing;
using Lucene.Index;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 stored fields format.
/// </para>
/// <para>
/// <b>Principle</b>
/// </para>
/// <para>
/// This <see cref="Lucene.Codecs.StoredFieldsFormat"/> compresses blocks of documents in order to improve the
/// compression ratio compared to document-level compression. It uses the <see href="http://code.google.com/p/lz4/">LZ4</see> compression algorithm by default in 8KB blocks and
/// shared dictionaries, which is fast to compress and very fast to decompress data. Although the
/// default compression method that is used (BEST_SPEED) focuses more on
/// speed than on compression ratio, it should provide interesting compression ratios for redundant
/// inputs (such as log files, HTML or plain text). For higher compression, you can choose (BEST_COMPRESSION), which uses the <see href="http://en.wikipedia.org/wiki/DEFLATE">DEFLATE</see> algorithm with 48KB blocks and shared
/// dictionaries for a better ratio at the expense of slower performance. These two options can be
/// configured like this:
/// </para>
/// <code>
///   // the default: for high performance
///   indexWriterConfig.setCodec(new Lucene100Codec(Mode.BEST_SPEED));
///   // instead for higher performance (but slower):
///   // indexWriterConfig.setCodec(new Lucene100Codec(Mode.BEST_COMPRESSION));
/// </code>
/// <para>
/// <b>File formats</b>
/// </para>
/// <para>
/// Stored fields are represented by three files:
/// </para>
/// <list type="number">
/// <item><description>A fields data file (extension <c>.fdt</c>). This file stores a compact
///       representation of documents in compressed blocks of 8KB or more. When writing a segment,
///       documents are appended to an in-memory <c>byte[]</c> buffer. When its size reaches
///       80KB or more, some metadata about the documents is flushed to disk, immediately followed by
///       a compressed representation of the buffer using the <see href="https://github.com/lz4/lz4">LZ4</see> <see href="http://fastcompression.blogspot.fr/2011/05/lz4-explained.html">compression
///       format</see>.
///        Notes
///       <list type="bullet">
/// <item><description>When at least one document in a chunk is large enough so that the chunk is larger
///             than 80KB, the chunk will actually be compressed in several LZ4 blocks of 8KB. This
///             allows <see cref="StoredFieldVisitor"/>s which are only interested in the first fields of a
///             document to not have to decompress 10MB of data if the document is 10MB, but only
///             8-16KB(may cross the block).</description></item>
/// <item><description>Given that the original lengths are written in the metadata of the chunk, the
///             decompressor can leverage this information to stop decoding as soon as enough data
///             has been decompressed.</description></item>
/// <item><description>In case documents are incompressible, the overhead of the compression format is less
///             than 0.5%.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>A fields index file (extension <c>.fdx</c>). This file stores two <see cref="Lucene.Util.Packed.DirectMonotonicWriter">monotonic arrays</see>, one for the first doc IDs of each block of
///       compressed documents, and another one for the corresponding offsets on disk. At search
///       time, the array containing doc IDs is binary-searched in order to find the block that
///       contains the expected doc ID, and the associated offset on disk is retrieved from the
///       second array.</description></item>
/// <item><description>A fields meta file (extension <c>.fdm</c>). This file stores metadata about the
///       monotonic arrays stored in the index file.</description></item>
/// </list>
///
/// <para>
/// <b>Known limitations</b>
/// </para>
/// <para>
/// This <see cref="Lucene.Codecs.StoredFieldsFormat"/> does not support individual documents larger than (<c>2&lt;sup&gt;31&lt;/sup&gt; - 2&lt;sup&gt;14&lt;/sup&gt;</c>) bytes.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene90StoredFieldsFormat : StoredFieldsFormat
{
    /// <summary>
    /// Configuration option for stored fields.
    /// </summary>
    public enum Mode
    {
        /// <summary>
        /// Trade compression ratio for retrieval speed.
        /// </summary>
        BEST_SPEED,
        /// <summary>
        /// Trade retrieval speed for compression ratio.
        /// </summary>
        BEST_COMPRESSION
    }

    /// <summary>
    /// Attribute key for compression mode.
    /// </summary>
    public static readonly string MODE_KEY = typeof(Lucene90StoredFieldsFormat).GetSimpleName() + ".mode";
    internal readonly Mode mode;
    /// <summary>
    /// Stored fields format with default options
    /// </summary>
    public Lucene90StoredFieldsFormat() : this(Mode.BEST_SPEED)
    {
    }

    /// <summary>
    /// Stored fields format with specified mode
    /// </summary>
    public Lucene90StoredFieldsFormat(Mode mode)
    {
        this.mode = Objects.RequireNonNull(mode);
    }

    public override StoredFieldsReader FieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context)
    {
        string value = si.GetAttribute(MODE_KEY);
        if (value == null)
        {
            throw new InvalidOperationException("missing value for " + MODE_KEY + " for segment: " + si.name);
        }

        Mode mode = Enum.Parse<Mode>(value);
        return Impl(mode).FieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Directory directory, SegmentInfo si, IOContext context)
    {
        string previous = si.PutAttribute(MODE_KEY, mode.Name());
        if (previous != null && previous.Equals(mode.Name()) == false)
        {
            throw new InvalidOperationException("found existing value for " + MODE_KEY + " for segment: " + si.name + "old=" + previous + ", new=" + mode.Name());
        }

        return Impl(mode).FieldsWriter(directory, si, context);
    }

    internal virtual StoredFieldsFormat Impl(Mode mode)
    {
        switch (mode)
        {
            case Mode.BEST_SPEED:
                return new Lucene90CompressingStoredFieldsFormat("Lucene90StoredFieldsFastData", BEST_SPEED_MODE, BEST_SPEED_BLOCK_LENGTH, 1024, 10);
            case Mode.BEST_COMPRESSION:
                return new Lucene90CompressingStoredFieldsFormat("Lucene90StoredFieldsHighData", BEST_COMPRESSION_MODE, BEST_COMPRESSION_BLOCK_LENGTH, 4096, 10);
            default:
                throw new InvalidOperationException();
        }
    }

    // Shoot for 10 sub blocks of 48kB each.
    private static readonly int BEST_COMPRESSION_BLOCK_LENGTH = 10 * 48 * 1024;
    /// <summary>
    /// Compression mode for <see cref="Mode.BEST_COMPRESSION"/>
    /// </summary>
    public static readonly CompressionMode BEST_COMPRESSION_MODE = new DeflateWithPresetDictCompressionMode();
    // Shoot for 10 sub blocks of 8kB each.
    private static readonly int BEST_SPEED_BLOCK_LENGTH = 10 * 8 * 1024;
    /// <summary>
    /// Compression mode for <see cref="Mode.BEST_SPEED"/>
    /// </summary>
    public static readonly CompressionMode BEST_SPEED_MODE = new LZ4WithPresetDictCompressionMode();
}
