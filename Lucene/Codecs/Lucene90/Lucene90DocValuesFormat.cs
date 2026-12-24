using Lucene.Index;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 DocValues format.
/// </para>
/// <para>
/// Documents that have a value for the field are encoded in a way that it is always possible to
/// know the ordinal of the current document in the set of documents that have a value. For instance,
/// say the set of documents that have a value for the field is <c>{1, 5, 6, 11}</c>. When the
/// iterator is on <c>6</c>, it knows that this is the 3rd item of the set. This way, values
/// can be stored densely and accessed based on their index at search time. If all documents in a
/// segment have a value for the field, the index is the same as the doc ID, so this case is encoded
/// implicitly and is very fast at query time. On the other hand if some documents are missing a
/// value for the field then the set of documents that have a value is encoded into blocks. All doc
/// IDs that share the same upper 16 bits are encoded into the same block with the following
/// strategies:
/// </para>
/// <list type="bullet">
/// <item><description>SPARSE: This strategy is used when a block contains at most 4095 documents. The lower 16
///       bits of doc IDs are stored as <see cref="Lucene.Store.DataOutput.WriteShort(short)">shorts</see> while the upper
///       16 bits are given by the block ID.</description></item>
/// <item><description>DENSE: This strategy is used when a block contains between 4096 and 65535 documents. The
///       lower bits of doc IDs are stored in a bit set. Advancing &lt; 512 documents is performed
///       using ntz operations while the index is computed
///       by accumulating the bit counts of the visited longs. Advancing
///       &gt;= 512 documents is performed by skipping to the start of the needed 512 document
///       sub-block and iterating to the specific document within that block. The index for the
///       sub-block that is skipped to is retrieved from a rank-table positioned before the bit set.
///       The rank-table holds the origo index numbers for all 512 documents sub-blocks, represented
///       as an unsigned short for each 128 blocks.</description></item>
/// <item><description>ALL: This strategy is used when a block contains exactly 65536 documents, meaning that the
///       block is full. In that case doc IDs do not need to be stored explicitly. This is typically
///       faster than both SPARSE and DENSE which is a reason why it is preferable to have all
///       documents that have a value for a field using contiguous doc IDs, for instance by using
///       index sorting.</description></item>
/// </list>
/// <para>
/// Skipping blocks to arrive at a wanted document is either done on an iterative basis or by
/// using the jump-table stored at the end of the chain of blocks. The jump-table holds the offset as
/// well as the index for all blocks, packed in a single long per block.
/// </para>
/// <para>
/// Then the five per-document value types (Numeric,Binary,Sorted,SortedSet,SortedNumeric) are
/// encoded using the following strategies:
/// </para>
/// <para>
/// NUMERIC:
/// </para>
/// <list type="bullet">
/// <item><description>Delta-compressed: per-document integers written as deltas from the minimum value,
///       compressed with bitpacking. For more information, see <see cref="Lucene.Util.Packed.DirectWriter"/>.</description></item>
/// <item><description>Table-compressed: when the number of unique values is very small (&lt; 256), and when there
///       are unused "gaps" in the range of values used (such as <see cref="Lucene.Util.SmallFloat"/>), a lookup table
///       is written instead. Each per-document entry is instead the ordinal to this table, and those
///       ordinals are compressed with bitpacking (<see cref="Lucene.Util.Packed.DirectWriter"/>).</description></item>
/// <item><description>GCD-compressed: when all numbers share a common divisor, such as dates, the greatest common
///       denominator (GCD) is computed, and quotients are stored using Delta-compressed Numerics.</description></item>
/// <item><description>Monotonic-compressed: when all numbers are monotonically increasing offsets, they are
///       written as blocks of bitpacked integers, encoding the deviation from the expected delta.</description></item>
/// <item><description>Const-compressed: when there is only one possible value, no per-document data is needed and
///       this value is encoded alone.</description></item>
/// <item><description>Skip-index-encoded: when the field has a skip index, every document has exactly one value
///       and every interval of the skip index holds a single value, no per-document data is needed
///       as values are read from the skip index (since version 4).</description></item>
/// </list>
/// <para>
/// Depending on calculated gains, the numbers might be split into blocks of 16384 values. In that
/// case, a jump-table with block offsets is appended to the blocks for O(1) access to the needed
/// block.
/// </para>
/// <para>
/// BINARY:
/// </para>
/// <list type="bullet">
/// <item><description>Fixed-width Binary: one large concatenated byte[] is written, along with the fixed length.
///       Each document's value can be addressed directly with multiplication (<c>docID * length</c>).</description></item>
/// <item><description>Variable-width Binary: one large concatenated byte[] is written, along with end addresses
///       for each document. The addresses are written as Monotonic-compressed numerics.</description></item>
/// <item><description>Prefix-compressed Binary: values are written in chunks of 16, with the first value written
///       completely and other values sharing prefixes. chunk addresses are written as
///       Monotonic-compressed numerics. A reverse lookup index is written from a portion of every
///       1024th term.</description></item>
/// </list>
/// <para>
/// SORTED:
/// </para>
/// <list type="bullet">
/// <item><description>Sorted: a mapping of ordinals to deduplicated terms is written as Prefix-compressed Binary,
///       along with the per-document ordinals written using one of the numeric strategies above.</description></item>
/// </list>
/// <para>
/// SORTED_SET:
/// </para>
/// <list type="bullet">
/// <item><description>Single: if all documents have 0 or 1 value, then data are written like SORTED.</description></item>
/// <item><description>SortedSet: a mapping of ordinals to deduplicated terms is written as Binary, an ordinal
///       list and per-document index into this list are written using the numeric strategies above.</description></item>
/// </list>
/// <para>
/// SORTED_NUMERIC:
/// </para>
/// <list type="bullet">
/// <item><description>Single: if all documents have 0 or 1 value, then data are written like NUMERIC.</description></item>
/// <item><description>SortedNumeric: a value list and per-document index into this list are written using the
///       numeric strategies above.</description></item>
/// </list>
/// <para>
/// Files:
/// </para>
/// <list type="number">
/// <item><description><c>.dvd</c>: DocValues data</description></item>
/// <item><description><c>.dvm</c>: DocValues metadata</description></item>
/// <item><description><c>.dvs</c>: DocValues skip index (since version 1)</description></item>
/// <item><description><c>.dvp</c>: DocValues presence, i.e. the <see cref="IndexedDISI"/> for sparse fields
///       (since version 3)</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene90DocValuesFormat : DocValuesFormat
{
    private readonly int skipIndexIntervalSize;
    /// <summary>
    /// Default constructor.
    /// </summary>
    public Lucene90DocValuesFormat() : this(DEFAULT_SKIP_INDEX_INTERVAL_SIZE)
    {
    }

    /// <summary>
    /// Doc values fields format with specified skipIndexIntervalSize.
    /// </summary>
    public Lucene90DocValuesFormat(int skipIndexIntervalSize) : base("Lucene90")
    {
        if (skipIndexIntervalSize < 2)
        {
            throw new ArgumentException("skipIndexIntervalSize must be > 1, got [" + skipIndexIntervalSize + "]");
        }

        this.skipIndexIntervalSize = skipIndexIntervalSize;
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new Lucene90DocValuesConsumer(state, skipIndexIntervalSize, DATA_CODEC, DATA_EXTENSION, META_CODEC, META_EXTENSION, SKIP_INDEX_CODEC, SKIP_INDEX_EXTENSION, DISI_CODEC, DISI_EXTENSION);
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        return new Lucene90DocValuesProducer(state, DATA_CODEC, DATA_EXTENSION, META_CODEC, META_EXTENSION, SKIP_INDEX_CODEC, SKIP_INDEX_EXTENSION, DISI_CODEC, DISI_EXTENSION);
    }

    internal static readonly string DATA_CODEC = "Lucene90DocValuesData";
    internal static readonly string DATA_EXTENSION = "dvd";
    internal static readonly string META_CODEC = "Lucene90DocValuesMetadata";
    internal static readonly string META_EXTENSION = "dvm";
    internal static readonly string SKIP_INDEX_CODEC = "Lucene90DocValuesSkipIndex";
    internal static readonly string SKIP_INDEX_EXTENSION = "dvs";
    internal static readonly string DISI_CODEC = "Lucene90DocValuesDISI";
    internal static readonly string DISI_EXTENSION = "dvp";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_SKIPPER_SEPARATE_FILE = 1;
    internal static readonly int VERSION_SKIPPER_MAX_VALUE_COUNT = 2;
    // Moves the sparse-field IndexedDISI from .dvd into a dedicated .dvp file.
    internal static readonly int VERSION_DISI_SEPARATE_FILE = 3;
    // Dense single-valued fields whose skip index intervals each hold a single value don't write
    // values, they are read from the skip index instead.
    internal static readonly int VERSION_VALUES_FROM_SKIPPER = 4;
    internal static readonly int VERSION_CURRENT = VERSION_VALUES_FROM_SKIPPER;
    // indicates docvalues type
    internal static readonly byte NUMERIC = 0;
    internal static readonly byte BINARY = 1;
    internal static readonly byte SORTED = 2;
    internal static readonly byte SORTED_SET = 3;
    internal static readonly byte SORTED_NUMERIC = 4;
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;
    internal static readonly int NUMERIC_BLOCK_SHIFT = 14;
    internal static readonly int NUMERIC_BLOCK_SIZE = 1 << NUMERIC_BLOCK_SHIFT;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_SHIFT = 6;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_SIZE = 1 << TERMS_DICT_BLOCK_LZ4_SHIFT;
    internal static readonly int TERMS_DICT_BLOCK_LZ4_MASK = TERMS_DICT_BLOCK_LZ4_SIZE - 1;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_SHIFT = 10;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_SIZE = 1 << TERMS_DICT_REVERSE_INDEX_SHIFT;
    internal static readonly int TERMS_DICT_REVERSE_INDEX_MASK = TERMS_DICT_REVERSE_INDEX_SIZE - 1;
    // number of documents in an interval
    private static readonly int DEFAULT_SKIP_INDEX_INTERVAL_SIZE = 4096;
    // bytes on an interval:
    //   * 1 byte : number of levels
    //   * 16 bytes: min / max value,
    //   * 8 bytes:  min / max docID
    //   * 4 bytes: number of documents
    private static readonly long SKIP_INDEX_INTERVAL_BYTES = 29L;
    // number of intervals represented as a shift to create a new level, this is 1 << 3 == 8
    // intervals.
    internal static readonly int SKIP_INDEX_LEVEL_SHIFT = 3;
    // max number of levels
    // Increasing this number, it increases how much heap we need at index time.
    // we currently need (1 * 8 * 8 * 8)  = 512 accumulators on heap
    internal static readonly int SKIP_INDEX_MAX_LEVEL = 4;
    // number of bytes to skip when skipping a level. It does not take into account the
    // current interval that is being read.
    internal static readonly long[] SKIP_INDEX_JUMP_LENGTH_PER_LEVEL = new long[SKIP_INDEX_MAX_LEVEL];
    /// <summary>
    /// Default constructor.
    /// </summary>
    static Lucene90DocValuesFormat()
    {
        // Size of the interval minus read bytes (1 byte for level and 4 bytes for maxDocID)
        SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[0] = SKIP_INDEX_INTERVAL_BYTES - 5L;
        for (int level = 1; level < SKIP_INDEX_MAX_LEVEL; level++)
        {
            // jump from previous level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] = SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level - 1];
            // nodes added by new level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] += (1L << (level * SKIP_INDEX_LEVEL_SHIFT)) * SKIP_INDEX_INTERVAL_BYTES;
            // remove the byte levels added in the previous level
            SKIP_INDEX_JUMP_LENGTH_PER_LEVEL[level] -= (1L << ((level - 1) * SKIP_INDEX_LEVEL_SHIFT));
        }
    }
}
