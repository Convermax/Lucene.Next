using Lucene.Codecs.Lucene103.BlockTree;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// <para>
/// Lucene 10.4 postings format, which encodes postings in packed integer blocks for fast decode.
/// </para>
/// <para>
/// Basic idea:
/// </para>
/// <list type="bullet">
/// <item><description><b>Packed Blocks and VInt Blocks</b>:
///        In packed blocks, integers are encoded with the same bit width (<see cref="Lucene.Util.Packed.PackedInts">packed format</see>): the block size (i.e. number of integers inside block) is fixed (currently 256).
///       Additionally blocks that are all the same value are encoded in an optimized way.
///        In VInt blocks, integers are encoded as <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see>: the block
///       size is variable.</description></item>
/// <item><description><b>Block structure</b>:
///        When the postings are long enough, Lucene104PostingsFormat will try to encode most
///       integer data as a packed block.
///        Take a term with 259 documents as an example, the first 256 document ids are encoded as
///       one packed block, while the remaining 3 are encoded as one VInt block.
///        Different kinds of data are always encoded separately into different packed blocks, but
///       may possibly be interleaved into the same VInt block.
///        This strategy is applied to pairs: &lt;document number, frequency&gt;, &lt;position,
///       payload length&gt;, &lt;position, offset start, offset length&gt;, and &lt;position,
///       payload length, offsetstart, offset length&gt;.</description></item>
/// <item><description><b>Skipdata</b>:
///        Skipdata is interleaved with blocks on 2 levels. Level 0 skip data is interleaved
///       between every packed block. Level 1 skip data is interleaved between every 32 packed
///       blocks.</description></item>
/// <item><description><b>Positions, Payloads, and Offsets</b>:
///        A position is an integer indicating where the term occurs within one document. A payload
///       is a blob of metadata associated with current position. An offset is a pair of integers
///       indicating the tokenized start/end offsets for given term in current position: it is
///       essentially a specialized payload.
///        When payloads and offsets are not omitted, numPositions==numPayloads==numOffsets
///       (assuming a null payload contributes one count). As mentioned in block structure, it is
///       possible to encode these three either combined or separately.
///        In all cases, payloads and offsets are stored together. When encoded as a packed block,
///       position data is separated out as .pos, while payloads and offsets are encoded in .pay
///       (payload metadata will also be stored directly in .pay). When encoded as VInt blocks, all
///       these three are stored interleaved into the .pos (so is payload metadata).
///        With this strategy, the majority of payload and offset data will be outside .pos file.
///       So for queries that require only position data, running on a full index with payloads and
///       offsets, this reduces disk pre-fetches.</description></item>
/// </list>
/// <para>
/// Files and detailed format:
/// </para>
/// <list type="bullet">
/// <item><description><c>.tim</c>: Term Dictionary</description></item>
/// <item><description><c>.tip</c>: Term Index</description></item>
/// <item><description><c>.doc</c>: Frequencies and Skip Data</description></item>
/// <item><description><c>.pos</c>: Positions</description></item>
/// <item><description><c>.pay</c>: Payloads and Offsets</description></item>
/// </list>
/// <para>
/// &lt;dl&gt;
///   &lt;dd&gt;<b>Term Dictionary</b>
/// </para>
/// <para>
/// The .tim file contains the list of terms in each field along with per-term statistics
///       (such as docfreq) and pointers to the frequencies, positions, payload and skip data in the
///       .doc, .pos, and .pay files. See <see cref="Lucene103BlockTreeTermsWriter"/> for more details on
///       the format.
/// </para>
/// <para>
/// NOTE: The term dictionary can plug into different postings implementations: the postings
///       writer/reader are actually responsible for encoding and decoding the PostingsHeader and
///       TermMetadata sections described here:
/// </para>
/// <list type="bullet">
/// <item><description>PostingsHeader --&gt; Header, PackedBlockSize</description></item>
/// <item><description>TermMetadata --&gt; (DocFPDelta|SingletonDocID), PosFPDelta?, PosVIntBlockFPDelta?,
///             PayFPDelta?</description></item>
/// <item><description>Header, --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>PackedBlockSize, SingletonDocID --&gt; <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see></description></item>
/// <item><description>DocFPDelta, PosFPDelta, PayFPDelta, PosVIntBlockFPDelta --&gt; <see cref="Lucene.Store.DataOutput.WriteVLong">VLong</see></description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>Header is a <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see> storing the version
///             information for the postings.</description></item>
/// <item><description>PackedBlockSize is the fixed block size for packed blocks. In packed block, bit width
///             is determined by the largest integer. Smaller block size result in smaller variance
///             among width of integers hence smaller indexes. Larger block size result in more
///             efficient bulk i/o hence better acceleration. This value should always be a multiple
///             of 64, currently fixed as 256 as a tradeoff. It is also the skip interval used to
///             accelerate <c>Lucene.Index.PostingsEnum.Advance(int)</c>.</description></item>
/// <item><description>DocFPDelta determines the position of this term's TermFreqs within the .doc file. In
///             particular, it is the difference of file offset between this term's data and previous
///             term's data (or zero, for the first term in the block).On disk it is stored as the
///             difference from previous value in sequence.</description></item>
/// <item><description>PosFPDelta determines the position of this term's TermPositions within the .pos file.
///             While PayFPDelta determines the position of this term's &lt;TermPayloads,
///             TermOffsets?&gt; within the .pay file. Similar to DocFPDelta, it is the difference
///             between two file positions (or neglected, for fields that omit payloads and offsets).</description></item>
/// <item><description>PosVIntBlockFPDelta determines the position of this term's last TermPosition in last
///             pos packed block within the .pos file. It is synonym for PayVIntBlockFPDelta or
///             OffsetVIntBlockFPDelta. This is actually used to indicate whether it is necessary to
///             load following payloads and offsets from .pos instead of .pay. Every time a new block
///             of positions are to be loaded, the PostingsReader will use this value to check
///             whether current block is packed format or VInt. When packed format, payloads and
///             offsets are fetched from .pay, otherwise from .pos. (this value is neglected when
///             total number of positions i.e. totalTermFreq is less or equal to PackedBlockSize).</description></item>
/// <item><description>SingletonDocID is an optimization when a term only appears in one document. In this
///             case, instead of writing a file pointer to the .doc file (DocFPDelta), and then a
///             VIntBlock at that location, the single document ID is written to the term dictionary.</description></item>
/// </list>
/// <para>
/// &lt;/dl&gt;
///
///
///
/// &lt;dl&gt;
///   &lt;dd&gt;<b>Term Index</b>
/// </para>
/// <para>
/// The .tip file contains an index into the term dictionary, so that it can be accessed
///       randomly. See <see cref="Lucene103BlockTreeTermsWriter"/> for more details on the format.
/// &lt;/dl&gt;
///
///
///
/// &lt;dl&gt;
///   &lt;dd&gt;<b>Frequencies and Skip Data</b>
/// </para>
/// <para>
/// The .doc file contains the lists of documents which contain each term, along with the
///       frequency of the term in that document (except when frequencies are omitted: <c>IndexOptions.DOCS</c>). Skip data is saved at the end of each term's postings. The skip data
///       is saved once for the entire postings list.
/// </para>
/// <list type="bullet">
/// <item><description>docFile(.doc) --&gt; Header, &lt;TermFreqs&gt;^TermCount, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>TermFreqs --&gt; &lt;PackedBlock32&gt; ^PackedDocBlockNum/32, VIntBlock?</description></item>
/// <item><description>PackedBlock32 --&gt; Level1SkipData, &lt;PackedBlock&gt; ^32</description></item>
/// <item><description>PackedBlock --&gt; Level0SkipData, PackedDocDeltaBlock, PackedFreqBlock?</description></item>
/// <item><description>VIntBlock --&gt;
///             &lt;DocDelta[,Freq?]&gt;^DocFreq-PackedBlockSize*PackedDocBlockNum</description></item>
/// <item><description>Level1SkipData --&gt; DocDelta, DocFPDelta, Skip1NumBytes?, ImpactLength?, Impacts?,
///             PosFPDelta?, NextPosUpto?, PayFPDelta?, NextPayByteUpto?</description></item>
/// <item><description>Level0SkipData --&gt; Skip0NumBytes, DocDelta, DocFPDelta, PackedBlockLength,
///             ImpactLength?, Impacts?, PosFPDelta?, NextPosUpto?, PayFPDelta?, NextPayByteUpto?</description></item>
/// <item><description>PackedFreqBlock --&gt; <see cref="Lucene.Util.Packed.PackedInts">PackedInts</see>, uses patching</description></item>
/// <item><description>PackedDocDeltaBlock --&gt; <see cref="Lucene.Util.Packed.PackedInts">PackedInts</see>, does not use patching</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>PackedDocDeltaBlock is theoretically generated from two steps:
///             <list type="number">
/// <item><description>Calculate the difference between each document number and previous one, and get
///                   a d-gaps list (for the first document, use absolute value);</description></item>
/// <item><description>For those d-gaps from first one to
///                   PackedDocBlockNum*PackedBlockSizeth, separately encode as packed
///                   blocks.</description></item>
/// </list>
/// <para>
///             If frequencies are not omitted, PackedFreqBlock will be generated without d-gap step.</para></description></item>
/// <item><description>VIntBlock stores remaining d-gaps (along with frequencies when possible) with a
///             format that encodes DocDelta and Freq:
///              DocDelta: if frequencies are indexed, this determines both the document number and
///             the frequency. In particular, DocDelta/2 is the difference between this document
///             number and the previous document number (or zero when this is the first document in a
///             TermFreqs). When DocDelta is odd, the frequency is one. When DocDelta is even, the
///             frequency is read as another VInt. If frequencies are omitted, DocDelta contains the
///             gap (not multiplied by 2) between document numbers and no frequency information is
///             stored.
///              For example, the TermFreqs for a term which occurs once in document seven and
///             three times in document eleven, with frequencies indexed, would be the following
///             sequence of VInts:
///              15, 8, 3
///              If frequencies were omitted (<c>IndexOptions.DOCS</c>) it would be this sequence
///             of VInts instead:
///              7,4</description></item>
/// <item><description>PackedDocBlockNum is the number of packed blocks for current term's docids or
///             frequencies. In particular, PackedDocBlockNum = floor(DocFreq/PackedBlockSize)</description></item>
/// <item><description>On skip data, DocDelta is the delta between the last doc of the previous block - or
///             -1 if there is no previous block - and the last doc of this block. This helps know by
///             how much the doc ID should be incremented in case the block gets skipped.</description></item>
/// <item><description>Skip0Length is the length of skip data at level 0. Encoding it is useful when skip
///             data is never needed to quickly skip over skip data, e.g. if only using nextDoc(). It
///             is also used when only the first fields of skip data are needed, in order to skip
///             over remaining fields without reading them.</description></item>
/// <item><description>ImpactLength and Impacts are only stored if frequencies are indexed.</description></item>
/// <item><description>Since positions and payloads are also block encoded, the skip should skip to related
///             block first, then fetch the values according to in-block offset. PosFPSkip and
///             PayFPSkip record the file offsets of related block in .pos and .pay, respectively.
///             While PosBlockOffset indicates which value to fetch inside the related block
///             (PayBlockOffset is unnecessary since it is always equal to PosBlockOffset). Same as
///             DocFPSkip, the file offsets are relative to the start of current term's TermFreqs,
///             and stored as a difference sequence.</description></item>
/// <item><description>PayByteUpto indicates the start offset of the current payload. It is equivalent to
///             the sum of the payload lengths in the current block up to PosBlockOffset</description></item>
/// <item><description>ImpactLength is the total length of CompetitiveFreqDelta and CompetitiveNormDelta
///             pairs. CompetitiveFreqDelta and CompetitiveNormDelta are used to safely skip score
///             calculation for uncompetitive documents; See <c>Lucene.Codecs.CompetitiveImpactAccumulator</c> for more details.</description></item>
/// </list>
/// &lt;/dl&gt;
///
///
///
/// &lt;dl&gt;
///   &lt;dd&gt;<b>Positions</b>
///
/// <para>
/// The .pos file contains the lists of positions that each term occurs at within documents.
///       It also sometimes stores part of payloads and offsets for speedup.
/// </para>
/// <list type="bullet">
/// <item><description>PosFile(.pos) --&gt; Header, &lt;TermPositions&gt; ^TermCount, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>TermPositions --&gt; &lt;PackedPosDeltaBlock&gt; ^PackedPosBlockNum,
///             VIntBlock?</description></item>
/// <item><description>VIntBlock --&gt; &lt;PositionDelta[, PayloadLength?], PayloadData?, OffsetDelta?,
///             OffsetLength?&gt;^PosVIntCount</description></item>
/// <item><description>PackedPosDeltaBlock --&gt; <see cref="Lucene.Util.Packed.PackedInts">PackedInts</see></description></item>
/// <item><description>PositionDelta, OffsetDelta, OffsetLength --&gt; <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see></description></item>
/// <item><description>PayloadData --&gt; <see cref="Lucene.Store.DataOutput.WriteByte">byte</see>^PayLength</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>TermPositions are order by term (terms are implicit, from the term dictionary), and
///             position values for each term document pair are incremental, and ordered by document
///             number.</description></item>
/// <item><description>PackedPosBlockNum is the number of packed blocks for current term's positions,
///             payloads or offsets. In particular, PackedPosBlockNum =
///             floor(totalTermFreq/PackedBlockSize)</description></item>
/// <item><description>PosVIntCount is the number of positions encoded as VInt format. In particular,
///             PosVIntCount = totalTermFreq - PackedPosBlockNum*PackedBlockSize</description></item>
/// <item><description>The procedure how PackedPosDeltaBlock is generated is the same as PackedDocDeltaBlock
///             in chapter Frequencies and Skip Data.</description></item>
/// <item><description>PositionDelta is, if payloads are disabled for the term's field, the difference
///             between the position of the current occurrence in the document and the previous
///             occurrence (or zero, if this is the first occurrence in this document). If payloads
///             are enabled for the term's field, then PositionDelta/2 is the difference between the
///             current and the previous position. If payloads are enabled and PositionDelta is odd,
///             then PayloadLength is stored, indicating the length of the payload at the current
///             term position.</description></item>
/// <item><description>For example, the TermPositions for a term which occurs as the fourth term in one
///             document, and as the fifth and ninth term in a subsequent document, would be the
///             following sequence of VInts (payloads disabled):
///              4, 5, 4</description></item>
/// <item><description>PayloadData is metadata associated with the current term position. If PayloadLength
///             is stored at the current position, then it indicates the length of this payload. If
///             PayloadLength is not stored, then this payload has the same length as the payload at
///             the previous position.</description></item>
/// <item><description>OffsetDelta/2 is the difference between this position's startOffset from the previous
///             occurrence (or zero, if this is the first occurrence in this document). If
///             OffsetDelta is odd, then the length (endOffset-startOffset) differs from the previous
///             occurrence and an OffsetLength follows. Offset data is only written for <c>IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS</c>.</description></item>
/// </list>
/// <para>
/// &lt;/dl&gt;
///
///
///
/// &lt;dl&gt;
///   &lt;dd&gt;<b>Payloads and Offsets</b>
/// </para>
/// <para>
/// The .pay file will store payloads and offsets associated with certain term-document
///       positions. Some payloads and offsets will be separated out into .pos file, for performance
///       reasons.
/// </para>
/// <list type="bullet">
/// <item><description>PayFile(.pay): --&gt; Header, &lt;TermPayloads?, TermOffsets?&gt;
///             ^TermCount, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>TermPayloads --&gt; &lt;PackedPayLengthBlock, SumPayLength, PayData&gt;
///             ^PackedPayBlockNum</description></item>
/// <item><description>TermOffsets --&gt; &lt;PackedOffsetStartDeltaBlock, PackedOffsetLengthBlock&gt;
///             ^PackedPayBlockNum</description></item>
/// <item><description>PackedPayLengthBlock, PackedOffsetStartDeltaBlock, PackedOffsetLengthBlock --&gt;
///             <see cref="Lucene.Util.Packed.PackedInts">PackedInts</see></description></item>
/// <item><description>SumPayLength --&gt; <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see></description></item>
/// <item><description>PayData --&gt; <see cref="Lucene.Store.DataOutput.WriteByte">byte</see>^SumPayLength</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>The order of TermPayloads/TermOffsets will be the same as TermPositions, note that
///             part of payload/offsets are stored in .pos.</description></item>
/// <item><description>The procedure how PackedPayLengthBlock and PackedOffsetLengthBlock are generated is
///             the same as PackedFreqBlock in chapter Frequencies and Skip
///             Data. While PackedStartDeltaBlock follows a same procedure as
///             PackedDocDeltaBlock.</description></item>
/// <item><description>PackedPayBlockNum is always equal to PackedPosBlockNum, for the same term. It is also
///             synonym for PackedOffsetBlockNum.</description></item>
/// <item><description>SumPayLength is the total length of payloads written within one block, should be the
///             sum of PayLengths in one packed block.</description></item>
/// <item><description>PayLength in PackedPayLengthBlock is the length of each payload associated with the
///             current position.</description></item>
/// </list>
/// <para>
/// &lt;/dl&gt;
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene104PostingsFormat : PostingsFormat
{
    /// <summary>
    /// Filename extension for some small metadata about how postings are encoded.
    /// </summary>
    public static readonly string META_EXTENSION = "psm";
    /// <summary>
    /// Filename extension for document number, frequencies, and skip data. See chapter: Frequencies and Skip Data
    /// </summary>
    public static readonly string DOC_EXTENSION = "doc";
    /// <summary>
    /// Filename extension for positions. See chapter: Positions
    /// </summary>
    public static readonly string POS_EXTENSION = "pos";
    /// <summary>
    /// Filename extension for payloads and offsets. See chapter: Payloads and
    /// Offsets
    /// </summary>
    public static readonly string PAY_EXTENSION = "pay";
    /// <summary>
    /// Size of blocks.
    /// </summary>
    public static readonly int BLOCK_SIZE = ForUtil.BLOCK_SIZE;
    internal static readonly int BLOCK_MASK = BLOCK_SIZE - 1;
    /// <summary>
    /// We insert skip data on every block and every SKIP_FACTOR=32 blocks.
    /// </summary>
    public static readonly int LEVEL1_FACTOR = 32;
    /// <summary>
    /// Total number of docs covered by level 1 skip data: 32 * 256 = 8,192
    /// </summary>
    public static readonly int LEVEL1_NUM_DOCS = LEVEL1_FACTOR * BLOCK_SIZE;
    internal static readonly int LEVEL1_MASK = LEVEL1_NUM_DOCS - 1;
    /// <summary>
    /// Return the class that implements <see cref="ImpactsEnum"/> in this <see cref="Lucene.Codecs.PostingsFormat"/>. This is
    /// internally used to help the JVM make good inlining decisions.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Type GetImpactsEnumImpl()
    {
        return typeof(Lucene104PostingsReader.BlockPostingsEnum);
    }

    internal static readonly string TERMS_CODEC = "Lucene104PostingsWriterTerms";
    internal static readonly string META_CODEC = "Lucene104PostingsWriterMeta";
    internal static readonly string DOC_CODEC = "Lucene104PostingsWriterDoc";
    internal static readonly string POS_CODEC = "Lucene104PostingsWriterPos";
    internal static readonly string PAY_CODEC = "Lucene104PostingsWriterPay";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    private readonly int version;
    private readonly int minTermBlockSize;
    private readonly int maxTermBlockSize;
    /// <summary>
    /// Creates <c>Lucene104PostingsFormat</c> with default settings.
    /// </summary>
    public Lucene104PostingsFormat() : this(Lucene103BlockTreeTermsWriter.DEFAULT_MIN_BLOCK_SIZE, Lucene103BlockTreeTermsWriter.DEFAULT_MAX_BLOCK_SIZE)
    {
    }

    /// <summary>
    /// Creates <c>Lucene104PostingsFormat</c> with custom values for <c>minBlockSize</c> and <c>maxBlockSize</c> passed to block terms dictionary.
    /// </summary>
    /// <remarks>See <c>Lucene103BlockTreeTermsWriter.Lucene103BlockTreeTermsWriter(SegmentWriteState, PostingsWriterBase, int, int)</c></remarks>
    public Lucene104PostingsFormat(int minTermBlockSize, int maxTermBlockSize) : this(minTermBlockSize, maxTermBlockSize, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Expert constructor that allows setting the version.
    /// </summary>
    public Lucene104PostingsFormat(int minTermBlockSize, int maxTermBlockSize, int version) : base("Lucene104")
    {
        if (version < VERSION_START || version > VERSION_CURRENT)
        {
            throw new ArgumentException("Version out of range: " + version);
        }

        this.version = version;
        Lucene103BlockTreeTermsWriter.ValidateSettings(minTermBlockSize, maxTermBlockSize);
        this.minTermBlockSize = minTermBlockSize;
        this.maxTermBlockSize = maxTermBlockSize;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state, version);
        try
        {
            return new Lucene103BlockTreeTermsWriter(state, postingsWriter, minTermBlockSize, maxTermBlockSize);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsWriter);
            throw;
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        try
        {
            return new Lucene103BlockTreeTermsReader(postingsReader, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsReader);
            throw;
        }
    }

    /// <summary>
    /// Holds all state required for <see cref="Lucene104PostingsReader"/> to produce a <c>Lucene.index.PostingsEnum</c> without re-seeking the terms dict.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public sealed class IntBlockTermState : BlockTermState
    {
        /// <summary>
        /// file pointer to the start of the doc ids enumeration, in <c>DOC_EXTENSION</c> file
        /// </summary>
        public long docStartFP;
        /// <summary>
        /// file pointer to the start of the positions enumeration, in <c>POS_EXTENSION</c> file
        /// </summary>
        public long posStartFP;
        /// <summary>
        /// file pointer to the start of the payloads enumeration, in <c>PAY_EXTENSION</c> file
        /// </summary>
        public long payStartFP;
        /// <summary>
        /// <para>
        /// file offset for the last position in the last block, if there are more than <see cref="ForUtil.BLOCK_SIZE"/> positions; otherwise -1
        /// </para>
        /// <para>
        /// One might think to use total term frequency to track how many positions are left to read
        /// as we decode the blocks, and decode the last block differently when num_left_positions &lt;
        /// BLOCK_SIZE. Unfortunately this won't work since the tracking will be messed up when we skip
        /// blocks as the skipper will only tell us new position offset (start of block) and number of
        /// positions to skip for that block, without telling us how many positions it has skipped.
        /// </para>
        /// </summary>
        public long lastPosBlockOffset;
        /// <summary>
        /// docid when there is a single pulsed posting, otherwise -1. freq is always implicitly
        /// totalTermFreq in this case.
        /// </summary>
        public int singletonDocID;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public IntBlockTermState()
        {
            lastPosBlockOffset = -1;
            singletonDocID = -1;
        }

        public override IntBlockTermState Clone()
        {
            IntBlockTermState other = new IntBlockTermState();
            other.CopyFrom(this);
            return other;
        }

        public override void CopyFrom(TermState _other)
        {
            base.CopyFrom(_other);
            IntBlockTermState other = (IntBlockTermState)_other;
            docStartFP = other.docStartFP;
            posStartFP = other.posStartFP;
            payStartFP = other.payStartFP;
            lastPosBlockOffset = other.lastPosBlockOffset;
            singletonDocID = other.singletonDocID;
        }

        public override string ToString()
        {
            return base.ToString() + " docStartFP=" + docStartFP + " posStartFP=" + posStartFP + " payStartFP=" + payStartFP + " lastPosBlockOffset=" + lastPosBlockOffset + " singletonDocID=" + singletonDocID;
        }
    }
}
