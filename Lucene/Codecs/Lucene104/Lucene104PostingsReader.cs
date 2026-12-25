using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.Lucene104.Lucene104PostingsFormat;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Concrete class that reads docId(maybe frq,pos,offset,payloads) list with postings format.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene104PostingsReader : PostingsReaderBase
{
    internal static readonly VectorizationProvider vectorizationProvider = VectorizationProvider.GetInstance();

    // Ahead of Java: #17024, a postings enum allocates its buffers when it needs them
    /// <summary>
    /// Frequencies returned by postings enums that do not need frequencies. This array is shared
    /// across all such postings enums and must never be modified.
    /// </summary>
    private static readonly int[] AllOnesFreqs = Enumerable.Repeat(1, BlockSize).ToArray();

    private static bool AllOnes(int[] buffer)
    {
        foreach (int v in buffer)
        {
            if (v != 1)
            {
                return false;
            }
        }

        return true;
    }

    private readonly IndexInput docIn;
    private readonly IndexInput posIn;
    private readonly IndexInput payIn;
    private readonly int maxNumImpactsAtLevel0;
    private readonly int maxImpactNumBytesAtLevel0;
    private readonly int maxNumImpactsAtLevel1;
    private readonly int maxImpactNumBytesAtLevel1;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene104PostingsReader(SegmentReadState state)
    {
        string metaName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, Lucene104PostingsFormat.MetaExtension);
        long expectedDocFileLength, expectedPosFileLength, expectedPayFileLength;
        int version;
        using (ChecksumIndexInput metaIn = state.Directory.OpenChecksumInput(metaName))
        {
            try
            {
                version = CodecUtil.CheckIndexHeader(metaIn, MetaCodec, VersionStart, VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                maxNumImpactsAtLevel0 = metaIn.ReadInt();
                maxImpactNumBytesAtLevel0 = metaIn.ReadInt();
                maxNumImpactsAtLevel1 = metaIn.ReadInt();
                maxImpactNumBytesAtLevel1 = metaIn.ReadInt();
                expectedDocFileLength = metaIn.ReadLong();
                if (state.FieldInfos.HasProx)
                {
                    expectedPosFileLength = metaIn.ReadLong();
                    if (state.FieldInfos.HasPayloads || state.FieldInfos.HasOffsets)
                    {
                        expectedPayFileLength = metaIn.ReadLong();
                    }
                    else
                    {
                        expectedPayFileLength = -1;
                    }
                }
                else
                {
                    expectedPosFileLength = -1;
                    expectedPayFileLength = -1;
                }

                CodecUtil.CheckFooter(metaIn, null);
            }
            catch (Exception t)
            {
                if (metaIn != null)
                {
                    CodecUtil.CheckFooter(metaIn, t);
                    throw new InvalidOperationException("unreachable");
                }
                else
                {
                    throw;
                }
            }
        }
        IndexInput docIn = null;
        IndexInput posIn = null;
        IndexInput payIn = null;
        string docName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, Lucene104PostingsFormat.DocExtension);
        try
        {
            docIn = state.Directory.OpenInput(docName, state.Context.WithHints(FileTypeHint.Data, FileDataHint.Postings));
            CodecUtil.CheckIndexHeader(docIn, DocCodec, version, version, state.SegmentInfo.Id, state.SegmentSuffix);
            CodecUtil.RetrieveChecksum(docIn, expectedDocFileLength);
            if (state.FieldInfos.HasProx)
            {
                string proxName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, Lucene104PostingsFormat.PosExtension);
                posIn = state.Directory.OpenInput(proxName, state.Context.WithHints(FileTypeHint.Data));
                CodecUtil.CheckIndexHeader(posIn, PosCodec, version, version, state.SegmentInfo.Id, state.SegmentSuffix);
                CodecUtil.RetrieveChecksum(posIn, expectedPosFileLength);
                if (state.FieldInfos.HasPayloads || state.FieldInfos.HasOffsets)
                {
                    string payName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, Lucene104PostingsFormat.PayExtension);
                    payIn = state.Directory.OpenInput(payName, state.Context.WithHints(FileTypeHint.Data));
                    CodecUtil.CheckIndexHeader(payIn, PayCodec, version, version, state.SegmentInfo.Id, state.SegmentSuffix);
                    CodecUtil.RetrieveChecksum(payIn, expectedPayFileLength);
                }
            }

            this.docIn = docIn;
            this.posIn = posIn;
            this.payIn = payIn;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, docIn, posIn, payIn);
            throw;
        }
    }

    public override void Init(IndexInput termsIn, SegmentReadState state)
    {
        // Make sure we are talking to the matching postings writer
        CodecUtil.CheckIndexHeader(termsIn, TermsCodec, VersionStart, VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
        int indexBlockSize = termsIn.ReadVInt();
        if (indexBlockSize != BlockSize)
        {
            throw new InvalidOperationException("index-time BLOCK_SIZE (" + indexBlockSize + ") != read-time BLOCK_SIZE (" + BlockSize + ")");
        }
    }

    internal static void PrefixSum(int[] buffer, int count, int @base)
    {
        int sum = @base;
        for (int i = 0; i < count; ++i)
        {
            sum += buffer[i];
            buffer[i] = sum;
        }
    }

    public override BlockTermState NewTermState()
    {
        return new IntBlockTermState();
    }

    public override void Dispose()
    {
        IOUtils.Dispose(docIn, posIn, payIn);
    }

    public override void DecodeTerm(DataInput @in, FieldInfo fieldInfo, BlockTermState _termState, bool absolute)
    {
        IntBlockTermState termState = (IntBlockTermState)_termState;
        if (absolute)
        {
            termState.DocStartFP = 0;
            termState.PosStartFP = 0;
            termState.PayStartFP = 0;
        }

        long l = @in.ReadVLong();
        if ((l & 0x01) == 0)
        {
            termState.DocStartFP += l >>> 1;
            if (termState.DocFreq == 1)
            {
                termState.SingletonDocID = @in.ReadVInt();
            }
            else
            {
                termState.SingletonDocID = -1;
            }
        }
        else
        {
            if (Asserts.Enabled && !(absolute == false))
                throw new InvalidOperationException("absolute==false");
            if (Asserts.Enabled && !(termState.SingletonDocID != -1))
                throw new InvalidOperationException("termState.singletonDocID!=-1");
            termState.SingletonDocID += (int)BitUtil.ZigZagDecode(l >>> 1);
        }

        if (fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions))
        {
            termState.PosStartFP += @in.ReadVLong();
            if (fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets) || fieldInfo.HasPayloads)
            {
                termState.PayStartFP += @in.ReadVLong();
            }

            if (termState.TotalTermFreq > BlockSize)
            {
                termState.LastPosBlockOffset = @in.ReadVLong();
            }
            else
            {
                termState.LastPosBlockOffset = -1;
            }
        }
    }

    public override PostingsEnum GetPostings(FieldInfo fieldInfo, BlockTermState termState, PostingsEnum reuse, int flags)
    {
        return (reuse is BlockPostingsEnum everythingEnum && everythingEnum.CanReuse(docIn, fieldInfo, flags, false) ? everythingEnum : new BlockPostingsEnum(fieldInfo, flags, false, this)).Reset((IntBlockTermState)termState, flags);
    }

    public override ImpactsEnum GetImpacts(FieldInfo fieldInfo, BlockTermState state, int flags)
    {
        return new BlockPostingsEnum(fieldInfo, flags, true, this).Reset((IntBlockTermState)state, flags);
    }

    private static int SumOverRange(int[] arr, int start, int end)
    {
        int res = 0;
        for (int i = start; i < end; i++)
        {
            res += arr[i];
        }

        return res;
    }

    internal sealed class BlockPostingsEnum : ImpactsEnum
    {
        internal enum DeltaEncoding
        {
            /// <summary>
            /// Deltas between consecutive docs are stored as packed integers, ie. the block is encoded
            /// using Frame Of Reference (FOR).
            /// </summary>
            Packed,
            /// <summary>
            /// Deltas between consecutive docs are stored using unary coding, ie. <c>delta-1</c> zero
            /// bits followed by a one bit, ie. the block is encoded as an offset plus a bit set.
            /// </summary>
            Unary
        }

        private ForUtil forUtil;
        private PForUtil pforUtil;
        /* Variables that store the content of a block and the current position within this block */
        /* Shared variables */
        private DeltaEncoding encoding;
        // doc we last read
        private int doc;
        /* Variables when the block is stored as packed deltas (Frame Of Reference) */
        private readonly int[] docBuffer = new int[BlockSize];
        /* Variables when the block is stored as a bit set */
        // Since we use a bit set when it's more storage-efficient, the bit set cannot have more than
        // BlockSize*32 bits, which is the maximum possible storage requirement with FOR.
        // Ahead of Java: #17024. Lazily allocated: only needed if at least one block of the postings list is encoded as a bit
        // set, which requires at least BlockSize docs and is unlikely for low-frequency terms.
        private FixedBitSet docBitSet;
        private int docBitSetBase;
        // Reuse docBuffer for cumulative pop counts of the words of the bit set.
        private readonly int[] docCumulativeWordPopCounts;
        // level 0 skip data
        private int level0LastDocID;
        private long level0DocEndFP;
        // level 1 skip data
        private int level1LastDocID;
        private long level1DocEndFP;
        private int level1DocCountUpto;
        // number of docs in this posting list
        private int docFreq;
        // sum of freqBuffer in this posting list (or docFreq when omitted)
        private long totalTermFreq;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        // number of remaining docs in this postings list
        private int docCountLeft;
        // last doc ID of the previous block
        private int prevDocID;
        private int docBufferSize;
        private int docBufferUpto;
        private IndexInput docIn;
        private PostingDecodingUtil docInUtil;

        // Shared and read-only (AllOnesFreqs) if frequencies are not needed.
        private readonly int[] freqBuffer;
        private readonly int[] posDeltaBuffer;
        private readonly int[] payloadLengthBuffer;
        private readonly int[] offsetStartDeltaBuffer;
        private readonly int[] offsetLengthBuffer;
        private byte[] payloadBytes;
        private int payloadByteUpto;
        private int payloadLength;
        private int lastStartOffset;
        private int startOffset;
        private int endOffset;
        private int posBufferUpto;
        internal readonly IndexInput posIn;
        internal readonly PostingDecodingUtil posInUtil;
        internal readonly IndexInput payIn;
        internal readonly PostingDecodingUtil payInUtil;
        internal readonly BytesRef payload;
        internal readonly IndexOptions options;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        internal readonly bool indexHasOffsetsOrPayloads;
        internal readonly int flags;
        internal readonly bool needsFreq;
        internal readonly bool needsPos;
        internal readonly bool needsOffsets;
        internal readonly bool needsPayloads;
        internal readonly bool needsOffsetsOrPayloads;
        internal readonly bool needsImpacts;
        internal readonly bool needsDocsAndFreqsOnly;
        // offset of the freq block
        private long freqFP;
        // current position
        private int position;
        // value of docBufferUpto on the last doc ID when positions have been read
        private int posDocBufferUpto;
        // how many positions "behind" we are; nextPosition must
        // skip these to "catch up":
        private int posPendingCount;
        // File pointer where the last (vInt encoded) pos delta
        // block is.  We need this to know whether to bulk
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        // level 0 skip data
        private long level0PosEndFP;
        private int level0BlockPosUpto;
        private long level0PayEndFP;
        private int level0BlockPayUpto;
        private readonly BytesRef level0SerializedImpacts;
        // level 1 skip data
        private long level1PosEndFP;
        private int level1BlockPosUpto;
        private long level1PayEndFP;
        private int level1BlockPayUpto;
        private readonly BytesRef level1SerializedImpacts;
        private readonly FreqAndNormBuffer impactBuffer;
        // true if we shallow-advanced to a new block that we have not decoded yet
        private bool needsRefilling;
        public BlockPostingsEnum(FieldInfo fieldInfo, int flags, bool needsImpacts, Lucene104PostingsReader pclass)
        {
            this.pclass = pclass;
            docCumulativeWordPopCounts = docBuffer;
            options = fieldInfo.IndexOptions;
            indexHasFreq = options.Subsumes(IndexOptions.DocsAndFreqs);
            indexHasPos = options.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
            indexHasOffsets = options.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
            indexHasPayloads = fieldInfo.HasPayloads;
            indexHasOffsetsOrPayloads = indexHasOffsets || indexHasPayloads;
            this.flags = flags;
            needsFreq = indexHasFreq && PostingsEnum.FeatureRequested(flags, PostingsEnum.Freqs);
            needsPos = indexHasPos && PostingsEnum.FeatureRequested(flags, PostingsEnum.Positions);
            needsOffsets = indexHasOffsets && PostingsEnum.FeatureRequested(flags, PostingsEnum.Offsets);
            needsPayloads = indexHasPayloads && PostingsEnum.FeatureRequested(flags, PostingsEnum.Payloads);
            needsOffsetsOrPayloads = needsOffsets || needsPayloads;
            this.needsImpacts = needsImpacts;
            needsDocsAndFreqsOnly = needsPos == false && needsImpacts == false;
            // Ahead of Java: #17024. If frequencies are not needed, #freq() always returns 1. Use a shared read-only buffer
            // rather than allocating and filling one buffer per postings enum.
            freqBuffer = needsFreq ? new int[BlockSize] : AllOnesFreqs;

            if (needsImpacts)
            {
                impactBuffer = new FreqAndNormBuffer();
                // for dummy impacts
                int capacity = 1;
                if (needsFreq)
                {
                    capacity = Math.Max(this.pclass.maxNumImpactsAtLevel0, capacity);
                    capacity = Math.Max(this.pclass.maxNumImpactsAtLevel1, capacity);
                }

                impactBuffer.GrowNoCopy(capacity);
            }
            else
            {
                impactBuffer = null;
            }

            if (needsFreq && needsImpacts)
            {
                level0SerializedImpacts = new BytesRef(this.pclass.maxImpactNumBytesAtLevel0);
                level1SerializedImpacts = new BytesRef(this.pclass.maxImpactNumBytesAtLevel1);
            }
            else
            {
                level0SerializedImpacts = null;
                level1SerializedImpacts = null;
            }

            if (needsPos)
            {
                this.posIn = this.pclass.posIn.Clone();
                posInUtil = vectorizationProvider.NewPostingDecodingUtil(posIn);
                posDeltaBuffer = new int[BlockSize];
            }
            else
            {
                this.posIn = null;
                this.posInUtil = null;
                posDeltaBuffer = null;
            }

            if (needsOffsets || needsPayloads)
            {
                this.payIn = this.pclass.payIn.Clone();
                payInUtil = vectorizationProvider.NewPostingDecodingUtil(payIn);
            }
            else
            {
                this.payIn = null;
                payInUtil = null;
            }

            if (needsOffsets)
            {
                offsetStartDeltaBuffer = new int[BlockSize];
                offsetLengthBuffer = new int[BlockSize];
            }
            else
            {
                offsetStartDeltaBuffer = null;
                offsetLengthBuffer = null;
                startOffset = -1;
                endOffset = -1;
            }

            // Ahead of Java: #16248, only if the query asks for payloads, not whenever the field has them
            if (needsPayloads)
            {
                payloadLengthBuffer = new int[BlockSize];
                payloadBytes = new byte[128];
                payload = new BytesRef();
            }
            else
            {
                payloadLengthBuffer = null;
                payloadBytes = null;
                payload = null;
            }
            impacts = new AnonymousImpacts(this);
        }

        public bool CanReuse(IndexInput docIn, FieldInfo fieldInfo, int flags, bool needsImpacts)
        {
            return docIn == this.pclass.docIn && options == fieldInfo.IndexOptions && indexHasPayloads == fieldInfo.HasPayloads && this.flags == flags && this.needsImpacts == needsImpacts;
        }

        public BlockPostingsEnum Reset(IntBlockTermState termState, int flags)
        {
            if (Asserts.Enabled && !(needsFreq || (freqBuffer == AllOnesFreqs && AllOnes(freqBuffer))))
                throw new InvalidOperationException("shared read-only freq buffer was modified");
            docFreq = termState.DocFreq;
            singletonDocID = termState.SingletonDocID;
            if (docFreq > 1)
            {
                if (docIn == null)
                {
                    // lazy init
                    docIn = this.pclass.docIn.Clone();
                    docInUtil = vectorizationProvider.NewPostingDecodingUtil(docIn);
                }

                PrefetchPostings(docIn, termState);
            }

            if (forUtil == null && docFreq >= BlockSize)
            {
                forUtil = new ForUtil();
            }

            totalTermFreq = indexHasFreq ? termState.TotalTermFreq : termState.DocFreq;
            if (needsFreq && pforUtil == null && totalTermFreq >= BlockSize)
            {
                if (forUtil == null)
                {
                    forUtil = new ForUtil();
                }

                pforUtil = new PForUtil(forUtil);
            }

            // Where this term's postings start in the .pos file:
            long posTermStartFP = termState.PosStartFP;
            // Where this term's payloads/offsets start in the .pay
            // file:
            long payTermStartFP = termState.PayStartFP;
            if (posIn != null)
            {
                posIn.Seek(posTermStartFP);
                if (payIn != null)
                {
                    payIn.Seek(payTermStartFP);
                }
            }

            level1PosEndFP = posTermStartFP;
            level1PayEndFP = payTermStartFP;
            level0PosEndFP = posTermStartFP;
            level0PayEndFP = payTermStartFP;
            posPendingCount = 0;
            payloadByteUpto = 0;
            if (termState.TotalTermFreq < BlockSize)
            {
                lastPosBlockFP = posTermStartFP;
            }
            else if (termState.TotalTermFreq == BlockSize)
            {
                lastPosBlockFP = -1;
            }
            else
            {
                lastPosBlockFP = posTermStartFP + termState.LastPosBlockOffset;
            }

            level1BlockPosUpto = 0;
            level1BlockPayUpto = 0;
            level0BlockPosUpto = 0;
            level0BlockPayUpto = 0;
            posBufferUpto = BlockSize;
            doc = -1;
            prevDocID = -1;
            docCountLeft = docFreq;
            freqFP = -1L;
            level0LastDocID = -1;
            if (docFreq < Level1NumDocs)
            {
                level1LastDocID = NoMoreDocs;
                if (docFreq > 1)
                {
                    docIn.Seek(termState.DocStartFP);
                }
            }
            else
            {
                level1LastDocID = -1;
                level1DocEndFP = termState.DocStartFP;
            }

            level1DocCountUpto = 0;
            docBufferSize = BlockSize;
            docBufferUpto = BlockSize;
            posDocBufferUpto = BlockSize;
            return this;
        }

        public override int DocID => doc;

        public override int Freq
        {
            get
            {
                if (freqFP != -1)
                {
                    docIn.Seek(freqFP);
                    pforUtil.Decode(docInUtil, freqBuffer);
                    freqFP = -1;
                }

                return freqBuffer[docBufferUpto - 1];
            }
        }

        private void RefillFullBlock()
        {
            int bitsPerValue = (sbyte)docIn.ReadByte();
            if (bitsPerValue > 0)
            {
                // block is encoded as 256 packed integers that record the delta between doc IDs
                forUtil.Decode(bitsPerValue, docInUtil, docBuffer);
                PrefixSum(docBuffer, BlockSize, prevDocID);
                encoding = DeltaEncoding.Packed;
            }
            else
            {
                // block is encoded as a bit set
                if (Asserts.Enabled && !(level0LastDocID != NoMoreDocs))
                    throw new InvalidOperationException("level0LastDocID!=NO_MORE_DOCS");
                if (docBitSet == null)
                {
                    docBitSet = new FixedBitSet(BlockSize * (sizeof(int) * 8));
                }

                docBitSetBase = prevDocID + 1;
                int numLongs;
                if (bitsPerValue == 0)
                {
                    // 0 is used to record that all 256 docs in the block are consecutive
                    // 2
                    numLongs = BlockSize / (sizeof(long) * 8);
                    docBitSet.Set(0, BlockSize);
                }
                else
                {
                    numLongs = -bitsPerValue;
                    docIn.ReadLongs(docBitSet.Bits, 0, numLongs);
                }

                if (needsFreq)
                {
                    // Note: we know that BlockSize bits are set, so no need to compute the cumulative pop
                    // count at the last index, it will be BlockSize.
                    // Note: this for loop auto-vectorizes
                    for (int i = 0; i < numLongs - 1; ++i)
                    {
                        docCumulativeWordPopCounts[i] = LongUtils.BitCount(docBitSet.Bits[i]);
                    }

                    PrefixSum(docCumulativeWordPopCounts, numLongs - 1, 0);
                    docCumulativeWordPopCounts[numLongs - 1] = BlockSize;
                    if (Asserts.Enabled && !(docCumulativeWordPopCounts[numLongs - 2] + LongUtils.BitCount(docBitSet.Bits[numLongs - 1]) == BlockSize))
                        throw new InvalidOperationException("docCumulativeWordPopCounts[numLongs-2]+LongUtils.BitCount(docBitSet.GetBits()[numLongs-1])==BLOCK_SIZE");
                }

                encoding = DeltaEncoding.Unary;
            }

            if (indexHasFreq)
            {
                if (needsFreq)
                {
                    freqFP = docIn.FilePointer;
                }

                PForUtil.Skip(docIn);
            }

            docCountLeft -= BlockSize;
            prevDocID = docBuffer[BlockSize - 1];
            docBufferUpto = 0;
            posDocBufferUpto = 0;
        }

        private void RefillRemainder()
        {
            if (Asserts.Enabled && !(docCountLeft >= 0 && docCountLeft < BlockSize))
                throw new InvalidOperationException("docCountLeft>=0&&docCountLeft<BLOCK_SIZE");
            if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                if (needsFreq)
                {
                    // freqBuffer is shared and must not be modified otherwise
                    freqBuffer[0] = (int)totalTermFreq;
                }

                docBuffer[1] = NoMoreDocs;
                if (Asserts.Enabled && !(freqFP == -1))
                    throw new InvalidOperationException("freqFP==-1");
                docCountLeft = 0;
                docBufferSize = 1;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, docCountLeft, indexHasFreq, needsFreq);
                PrefixSum(docBuffer, docCountLeft, prevDocID);
                docBuffer[docCountLeft] = NoMoreDocs;
                freqFP = -1L;
                docBufferSize = docCountLeft;
                docCountLeft = 0;
            }

            prevDocID = docBuffer[BlockSize - 1];
            docBufferUpto = 0;
            posDocBufferUpto = 0;
            encoding = DeltaEncoding.Packed;
            if (Asserts.Enabled && !(docBuffer[docBufferSize] == NoMoreDocs))
                throw new InvalidOperationException("docBuffer[docBufferSize]==NO_MORE_DOCS");
        }

        private void RefillDocs()
        {
            if (Asserts.Enabled && !(docCountLeft >= 0))
                throw new InvalidOperationException("docCountLeft>=0");
            if (docCountLeft >= BlockSize)
            {
                RefillFullBlock();
            }
            else
            {
                RefillRemainder();
            }
        }

        private void SkipLevel1To(int target)
        {
            while (true)
            {
                prevDocID = level1LastDocID;
                level0LastDocID = level1LastDocID;
                docIn.Seek(level1DocEndFP);
                level0PosEndFP = level1PosEndFP;
                level0BlockPosUpto = level1BlockPosUpto;
                level0PayEndFP = level1PayEndFP;
                level0BlockPayUpto = level1BlockPayUpto;
                docCountLeft = docFreq - level1DocCountUpto;
                level1DocCountUpto += Level1NumDocs;
                if (docCountLeft < Level1NumDocs)
                {
                    level1LastDocID = NoMoreDocs;
                    break;
                }

                level1LastDocID += docIn.ReadVInt();
                long delta = docIn.ReadVLong();
                level1DocEndFP = delta + docIn.FilePointer;
                if (indexHasFreq)
                {
                    long skip1EndFP = docIn.ReadShort() + docIn.FilePointer;
                    int numImpactBytes = docIn.ReadShort();
                    if (needsImpacts && level1LastDocID >= target)
                    {
                        docIn.ReadBytes(level1SerializedImpacts.Bytes, 0, numImpactBytes);
                        level1SerializedImpacts.Length = numImpactBytes;
                    }
                    else
                    {
                        docIn.SkipBytes(numImpactBytes);
                    }

                    if (indexHasPos)
                    {
                        level1PosEndFP += docIn.ReadVLong();
                        level1BlockPosUpto = docIn.ReadByte() & 0xFF;
                        if (indexHasOffsetsOrPayloads)
                        {
                            level1PayEndFP += docIn.ReadVLong();
                            level1BlockPayUpto = docIn.ReadVInt();
                        }
                    }

                    if (Asserts.Enabled && !(docIn.FilePointer == skip1EndFP))
                        throw new InvalidOperationException("docIn.GetFilePointer()==skip1EndFP");
                }

                if (level1LastDocID >= target)
                {
                    break;
                }
            }
        }

        private void DoMoveToNextLevel0Block()
        {
            if (Asserts.Enabled && !(doc == level0LastDocID))
                throw new InvalidOperationException("doc==level0LastDocID");
            if (posIn != null)
            {
                if (level0PosEndFP >= posIn.FilePointer)
                {
                    posIn.Seek(level0PosEndFP);
                    posPendingCount = level0BlockPosUpto;
                    if (payIn != null)
                    {
                        if (Asserts.Enabled && !(level0PayEndFP >= payIn.FilePointer))
                            throw new InvalidOperationException("level0PayEndFP>=payIn.GetFilePointer()");
                        payIn.Seek(level0PayEndFP);
                        payloadByteUpto = level0BlockPayUpto;
                    }

                    posBufferUpto = BlockSize;
                }
                else
                {
                    if (Asserts.Enabled && !(freqFP == -1L))
                        throw new InvalidOperationException("freqFP==-1L");
                    posPendingCount += SumOverRange(freqBuffer, posDocBufferUpto, BlockSize);
                }
            }

            if (docCountLeft >= BlockSize)
            {
                // level0NumBytes
                docIn.ReadVLong();
                int docDelta = ReadVInt15(docIn);
                level0LastDocID += docDelta;
                long blockLength = ReadVLong15(docIn);
                level0DocEndFP = docIn.FilePointer + blockLength;
                if (indexHasFreq)
                {
                    int numImpactBytes = docIn.ReadVInt();
                    if (needsImpacts)
                    {
                        docIn.ReadBytes(level0SerializedImpacts.Bytes, 0, numImpactBytes);
                        level0SerializedImpacts.Length = numImpactBytes;
                    }
                    else
                    {
                        docIn.SkipBytes(numImpactBytes);
                    }

                    if (indexHasPos)
                    {
                        level0PosEndFP += docIn.ReadVLong();
                        level0BlockPosUpto = docIn.ReadByte() & 0xFF;
                        if (indexHasOffsetsOrPayloads)
                        {
                            level0PayEndFP += docIn.ReadVLong();
                            level0BlockPayUpto = docIn.ReadVInt();
                        }
                    }
                }

                RefillFullBlock();
            }
            else
            {
                level0LastDocID = NoMoreDocs;
                RefillRemainder();
            }
        }

        private void MoveToNextLevel0Block()
        {
            if (doc == level1LastDocID)
            {
                // advance level 1 skip data
                SkipLevel1To(doc + 1);
            }

            // Now advance level 0 skip data
            prevDocID = level0LastDocID;
            if (needsDocsAndFreqsOnly && docCountLeft >= BlockSize)
            {
                // Optimize the common path for exhaustive evaluation
                long level0NumBytes = docIn.ReadVLong();
                long level0End = docIn.FilePointer + level0NumBytes;
                level0LastDocID += ReadVInt15(docIn);
                docIn.Seek(level0End);
                RefillFullBlock();
            }
            else
            {
                DoMoveToNextLevel0Block();
            }
        }

        private void ReadLevel0PosData()
        {
            level0PosEndFP += docIn.ReadVLong();
            level0BlockPosUpto = docIn.ReadByte() & 0xFF;
            if (indexHasOffsetsOrPayloads)
            {
                level0PayEndFP += docIn.ReadVLong();
                level0BlockPayUpto = docIn.ReadVInt();
            }
        }

        private void SeekPosData(long posFP, int posUpto, long payFP, int payUpto)
        {
            // If nextBlockPosFP is less than the current FP, it means that the block of positions for
            // the first docs of the next block are already decoded. In this case we just accumulate
            // frequencies into posPendingCount instead of seeking backwards and decoding the same pos
            // block again.
            if (posFP >= posIn.FilePointer)
            {
                posIn.Seek(posFP);
                posPendingCount = posUpto;
                if (payIn != null)
                {
                    // needs payloads or offsets
                    if (Asserts.Enabled && !(level0PayEndFP >= payIn.FilePointer))
                        throw new InvalidOperationException("level0PayEndFP>=payIn.GetFilePointer()");
                    payIn.Seek(payFP);
                    payloadByteUpto = payUpto;
                }

                posBufferUpto = BlockSize;
            }
            else
            {
                posPendingCount += SumOverRange(freqBuffer, posDocBufferUpto, BlockSize);
            }
        }

        private void SkipLevel0To(int target)
        {
            long posFP;
            int posUpto;
            long payFP;
            int payUpto;
            while (true)
            {
                prevDocID = level0LastDocID;
                posFP = level0PosEndFP;
                posUpto = level0BlockPosUpto;
                payFP = level0PayEndFP;
                payUpto = level0BlockPayUpto;
                if (docCountLeft >= BlockSize)
                {
                    long numSkipBytes = docIn.ReadVLong();
                    long skip0End = docIn.FilePointer + numSkipBytes;
                    int docDelta = ReadVInt15(docIn);
                    level0LastDocID += docDelta;
                    bool found = target <= level0LastDocID;
                    long blockLength = ReadVLong15(docIn);
                    level0DocEndFP = docIn.FilePointer + blockLength;
                    if (indexHasFreq)
                    {
                        if (found == false && needsPos == false)
                        {
                            docIn.Seek(skip0End);
                        }
                        else
                        {
                            int numImpactBytes = docIn.ReadVInt();
                            if (needsImpacts && found)
                            {
                                docIn.ReadBytes(level0SerializedImpacts.Bytes, 0, numImpactBytes);
                                level0SerializedImpacts.Length = numImpactBytes;
                            }
                            else
                            {
                                docIn.SkipBytes(numImpactBytes);
                            }

                            if (needsPos)
                            {
                                ReadLevel0PosData();
                            }
                            else
                            {
                                docIn.Seek(skip0End);
                            }
                        }
                    }

                    if (found)
                    {
                        break;
                    }

                    docIn.Seek(level0DocEndFP);
                    docCountLeft -= BlockSize;
                }
                else
                {
                    level0LastDocID = NoMoreDocs;
                    break;
                }
            }

            if (posIn != null)
            {
                // needs positions
                SeekPosData(posFP, posUpto, payFP, payUpto);
            }
        }

        public override void AdvanceShallow(int target)
        {
            if (target > level0LastDocID)
            {
                // advance level 0 skip data
                DoAdvanceShallow(target);
                needsRefilling = true;
            }
        }

        private void DoAdvanceShallow(int target)
        {
            if (target > level1LastDocID)
            {
                // advance skip data on level 1
                SkipLevel1To(target);
            }
            else if (needsRefilling)
            {
                docIn.Seek(level0DocEndFP);
                docCountLeft -= BlockSize;
            }

            SkipLevel0To(target);
        }

        /// <summary>
        /// The frequency at once, or 0 if its block is not decoded yet.
        /// </summary>
        internal int DecodedFreq
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => freqFP == -1 ? Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(freqBuffer), docBufferUpto - 1) : 0;
        }

        public override int NextDoc()
        {
            if (doc == level0LastDocID || needsRefilling)
            {
                if (needsRefilling)
                {
                    RefillDocs();
                    needsRefilling = false;
                }
                else
                {
                    MoveToNextLevel0Block();
                }
            }

            switch (encoding)
            {
                case DeltaEncoding.Packed:
                    doc = docBuffer[docBufferUpto];
                    break;
                case DeltaEncoding.Unary:
                    int next = docBitSet.NextSetBit(doc - docBitSetBase + 1);
                    if (Asserts.Enabled && !(next != NoMoreDocs))
                        throw new InvalidOperationException("next!=NO_MORE_DOCS");
                    doc = docBitSetBase + next;
                    break;
            }

            ++docBufferUpto;
            return this.doc;
        }

        public override int Advance(int target)
        {
            if (target > level0LastDocID || needsRefilling)
            {
                if (target > level0LastDocID)
                {
                    DoAdvanceShallow(target);
                }

                RefillDocs();
                needsRefilling = false;
            }

            switch (encoding)
            {
                case DeltaEncoding.Packed:
                    {
                        int next = VectorUtil.FindNextGEQ(docBuffer, target, docBufferUpto, docBufferSize);
                        this.doc = docBuffer[next];
                        docBufferUpto = next + 1;
                    }

                    break;
                case DeltaEncoding.Unary:
                    {
                        int next = docBitSet.NextSetBit(target - docBitSetBase);
                        if (Asserts.Enabled && !(next != NoMoreDocs))
                            throw new InvalidOperationException("next!=NO_MORE_DOCS");
                        this.doc = docBitSetBase + next;
                        if (needsFreq)
                        {
                            int wordIndex = next >> 6;
                            // Take the cumulative pop count for the given word, and subtract bits on the left of
                            // the current doc.
                            docBufferUpto = 1 + docCumulativeWordPopCounts[wordIndex] - LongUtils.BitCount(docBitSet.Bits[wordIndex] >>> next);
                        }
                        else
                        {
                            // When only docs needed and block is UNARY encoded, we do not need to maintain
                            // docBufferUpTo to record the iteration position in the block.
                            // docBufferUpTo == 0 means the block has not been iterated.
                            // docBufferUpTo != 0 means the block has been iterated.
                            docBufferUpto = 1;
                        }
                    }

                    break;
            }

            return doc;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (doc >= upTo)
            {
                return;
            }

            // Handle the current doc separately, it may be on the previous docBuffer.
            bitSet.Set(doc - offset);
            for (; ; )
            {
                if (doc == level0LastDocID)
                {
                    // refill
                    MoveToNextLevel0Block();
                }

                switch (encoding)
                {
                    case DeltaEncoding.Packed:
                        {
                            int start = docBufferUpto;
                            int end = ComputeBufferEndBoundary(upTo);
                            if (end != 0)
                            {
                                BufferIntoBitSet(start, end, bitSet, offset);
                                doc = docBuffer[end - 1];
                            }

                            docBufferUpto = end;
                            if (end != BlockSize)
                            {
                                // Either the block is a tail block, or the block did not fully match, we're done.
                                NextDoc();
                                if (Asserts.Enabled && !(doc >= upTo))
                                    throw new InvalidOperationException("doc>=upTo");
                                return;
                            }
                        }

                        break;
                    case DeltaEncoding.Unary:
                        {
                            int sourceFrom;
                            if (docBufferUpto == 0)
                            {
                                // start from beginning
                                sourceFrom = 0;
                            }
                            else
                            {
                                // start after the current doc
                                sourceFrom = doc - docBitSetBase + 1;
                            }

                            int destFrom = docBitSetBase - offset + sourceFrom;
                            if (Asserts.Enabled && !(level0LastDocID != NoMoreDocs))
                                throw new InvalidOperationException("level0LastDocID!=NO_MORE_DOCS");
                            int sourceTo = Math.Min(upTo, level0LastDocID + 1) - docBitSetBase;
                            if (sourceTo > sourceFrom)
                            {
                                FixedBitSet.OrRange(docBitSet, sourceFrom, bitSet, destFrom, sourceTo - sourceFrom);
                            }

                            if (docBitSetBase + sourceTo <= level0LastDocID)
                            {
                                // We stopped before the end of the current bit set, which means that we're done.
                                // Set the current doc before returning.
                                Advance(docBitSetBase + sourceTo);
                                return;
                            }

                            doc = level0LastDocID;
                            docBufferUpto = BlockSize;
                        }

                        break;
                }
            }
        }

        public override void NextPostings(int upTo, DocAndFloatFeatureBuffer buffer)
        {
            if (Asserts.Enabled && !(needsRefilling == false))
                throw new InvalidOperationException("needsRefilling==false");
            if (needsFreq == false)
            {
                base.NextPostings(upTo, buffer);
                return;
            }

            buffer.Size = 0;
            if (doc >= upTo)
            {
                return;
            }

            // Only return docs from the current block
            // +1 to make FixedBitSet#intoArray perform a bit faster, it uses a slower path if it doesn't
            // have a free slot after the last element
            buffer.GrowNoCopy(BlockSize + 1);
            upTo = (int)Math.Min(upTo, level0LastDocID + 1L);
            // Frequencies are decoded lazily, calling Freq makes sure that the freq block is decoded
            _ = Freq;
            int start = docBufferUpto - 1;
            switch (encoding)
            {
                case DeltaEncoding.Packed:
                    int end = ComputeBufferEndBoundary(upTo);
                    buffer.Size = end - start;
                    Array.Copy(docBuffer, start, buffer.Docs, 0, buffer.Size);
                    break;
                case DeltaEncoding.Unary:
                    buffer.Size = docBitSet.IntoArray(doc - docBitSetBase, upTo - docBitSetBase, docBitSetBase, buffer.Docs);
                    // buffer's capacity is BlockSize+1
                    if (Asserts.Enabled && !(buffer.Size < buffer.Docs.Length))
                        throw new InvalidOperationException("buffer.size<buffer.docs.length");
                    break;
            }

            if (Asserts.Enabled && !(buffer.Size > 0))
                throw new InvalidOperationException("buffer.size>0");
            // Java's compiler vectorizes this loop.
            int size = buffer.Size;
            float[] features = buffer.Features;
            int upToVector = 0;
            for (; upToVector <= size - Vector<int>.Count; upToVector += Vector<int>.Count)
            {
                Vector.ConvertToSingle(new Vector<int>(freqBuffer, start + upToVector)).CopyTo(features, upToVector);
            }

            for (int i = upToVector; i < size; ++i)
            {
                features[i] = freqBuffer[start + i];
            }

            Advance(upTo);
        }

        private int ComputeBufferEndBoundary(int upTo)
        {
            if (docBufferSize != 0 && docBuffer[docBufferSize - 1] < upTo)
            {
                // All docs in the buffer are under upTo
                return docBufferSize;
            }
            else
            {
                // Find the index of the first doc that is greater than or equal to upTo
                return VectorUtil.FindNextGEQ(docBuffer, upTo, docBufferUpto, docBufferSize);
            }
        }

        private void BufferIntoBitSet(int start, int end, FixedBitSet bitSet, int offset)
        {
            // bitSet#set and `doc - offset` get auto-vectorized
            for (int i = start; i < end; ++i)
            {
                int doc = docBuffer[i];
                bitSet.Set(doc - offset);
            }
        }

        public override int DocIDRunEnd
        {
            get
            {
                if (encoding == DeltaEncoding.Unary)
                {
                    // Note: this assumes that BlockSize == 256, this bit of the code would need to be changed
                    // if
                    // the block size was changed.
                    // Hack to avoid compiler warning that both sides of the equal sign are identical.
                    long blockSize = BlockSize;
                    if (Asserts.Enabled && !(blockSize == 4 * (sizeof(long) * 8)))
                        throw new InvalidOperationException("blockSize==4*(sizeof(long) * 8)");
                    bool level0IsDense = true;
                    for (int i = 0; i < 4; ++i)
                    {
                        if (docBitSet.Bits[i] != -1L)
                        {
                            level0IsDense = false;
                            break;
                        }
                    }

                    if (level0IsDense)
                    {
                        int level0DocCountUpto = docFreq - docCountLeft;
                        bool level1IsDense = level1LastDocID - level0LastDocID == level1DocCountUpto - level0DocCountUpto;
                        if (level1IsDense)
                        {
                            return level1LastDocID + 1;
                        }

                        return level0LastDocID + 1;
                    }
                }

                return base.DocIDRunEnd;
            }
        }

        private void SkipPositions(int freq)
        {
            // Skip positions now:
            int toSkip = posPendingCount - freq;
            int leftInBlock = BlockSize - posBufferUpto;
            if (toSkip < leftInBlock)
            {
                int end = posBufferUpto + toSkip;
                if (needsPayloads)
                {
                    payloadByteUpto += SumOverRange(payloadLengthBuffer, posBufferUpto, end);
                }

                posBufferUpto = end;
            }
            else
            {
                toSkip -= leftInBlock;
                while (toSkip >= BlockSize)
                {
                    if (Asserts.Enabled && !(posIn.FilePointer != lastPosBlockFP))
                        throw new InvalidOperationException("posIn.GetFilePointer()!=lastPosBlockFP");
                    PForUtil.Skip(posIn);
                    if (payIn != null)
                    {
                        if (indexHasPayloads)
                        {
                            // Skip payloadLength block:
                            PForUtil.Skip(payIn);
                            // Skip payloadBytes block:
                            int numBytes = payIn.ReadVInt();
                            payIn.Seek(payIn.FilePointer + numBytes);
                        }

                        if (indexHasOffsets)
                        {
                            PForUtil.Skip(payIn);
                            PForUtil.Skip(payIn);
                        }
                    }

                    toSkip -= BlockSize;
                }

                RefillPositions();
                if (needsPayloads)
                {
                    payloadByteUpto = SumOverRange(payloadLengthBuffer, 0, toSkip);
                }

                posBufferUpto = toSkip;
            }
        }

        private void RefillLastPositionBlock()
        {
            int count = (int)(totalTermFreq % BlockSize);
            int payloadLength = 0;
            int offsetLength = 0;
            payloadByteUpto = 0;
            for (int i = 0; i < count; i++)
            {
                int code = posIn.ReadVInt();
                if (indexHasPayloads)
                {
                    posDeltaBuffer[i] = code >>> 1;
                    if ((code & 1) != 0)
                    {
                        payloadLength = posIn.ReadVInt();
                    }

                    if (needsPayloads)
                    {
                        // needs payloads
                        payloadLengthBuffer[i] = payloadLength;
                        if (payloadLength != 0)
                        {
                            if (payloadByteUpto + payloadLength > payloadBytes.Length)
                            {
                                payloadBytes = ArrayUtil.Grow(payloadBytes, payloadByteUpto + payloadLength);
                            }

                            posIn.ReadBytes(payloadBytes, payloadByteUpto, payloadLength);
                            payloadByteUpto += payloadLength;
                        }
                    }
                    else
                    {
                        posIn.SkipBytes(payloadLength);
                    }
                }
                else
                {
                    posDeltaBuffer[i] = code;
                }

                if (indexHasOffsets)
                {
                    int deltaCode = posIn.ReadVInt();
                    if ((deltaCode & 1) != 0)
                    {
                        offsetLength = posIn.ReadVInt();
                    }

                    if (offsetStartDeltaBuffer != null)
                    {
                        // needs offsets
                        offsetStartDeltaBuffer[i] = deltaCode >>> 1;
                        offsetLengthBuffer[i] = offsetLength;
                    }
                }
            }

            payloadByteUpto = 0;
        }

        private void RefillOffsetsOrPayloads()
        {
            if (indexHasPayloads)
            {
                if (needsPayloads)
                {
                    pforUtil.Decode(payInUtil, payloadLengthBuffer);
                    int numBytes = payIn.ReadVInt();
                    if (numBytes > payloadBytes.Length)
                    {
                        payloadBytes = ArrayUtil.GrowNoCopy(payloadBytes, numBytes);
                    }

                    payIn.ReadBytes(payloadBytes, 0, numBytes);
                }
                else if (payIn != null)
                {
                    // needs offsets
                    // this works, because when writing a vint block we always force the first length to be
                    // written
                    // skip over lengths
                    PForUtil.Skip(payIn);
                    // read length of payloadBytes
                    int numBytes = payIn.ReadVInt();
                    // skip over payloadBytes
                    payIn.Seek(payIn.FilePointer + numBytes);
                }

                payloadByteUpto = 0;
            }

            if (indexHasOffsets)
            {
                if (needsOffsets)
                {
                    pforUtil.Decode(payInUtil, offsetStartDeltaBuffer);
                    pforUtil.Decode(payInUtil, offsetLengthBuffer);
                }
                else if (payIn != null)
                {
                    // needs payloads
                    // this works, because when writing a vint block we always force the first length to be
                    // written
                    // skip over starts
                    PForUtil.Skip(payIn);
                    // skip over lengths
                    PForUtil.Skip(payIn);
                }
            }
        }

        private void RefillPositions()
        {
            if (posIn.FilePointer == lastPosBlockFP)
            {
                RefillLastPositionBlock();
                return;
            }

            pforUtil.Decode(posInUtil, posDeltaBuffer);
            if (indexHasOffsetsOrPayloads)
            {
                RefillOffsetsOrPayloads();
            }
        }

        private void AccumulatePendingPositions()
        {
            // trigger lazy decoding of freqs
            int freq = Freq;
            posPendingCount += SumOverRange(freqBuffer, posDocBufferUpto, docBufferUpto);
            posDocBufferUpto = docBufferUpto;
            if (Asserts.Enabled && !(posPendingCount > 0))
                throw new InvalidOperationException("posPendingCount>0");
            if (posPendingCount > freq)
            {
                SkipPositions(freq);
                posPendingCount = freq;
            }
        }

        private void AccumulatePayloadAndOffsets()
        {
            if (needsPayloads)
            {
                payloadLength = payloadLengthBuffer[posBufferUpto];
                payload.Bytes = payloadBytes;
                payload.Offset = payloadByteUpto;
                payload.Length = payloadLength;
                payloadByteUpto += payloadLength;
            }

            if (needsOffsets)
            {
                startOffset = lastStartOffset + offsetStartDeltaBuffer[posBufferUpto];
                endOffset = startOffset + offsetLengthBuffer[posBufferUpto];
                lastStartOffset = startOffset;
            }
        }

        public override int NextPosition()
        {
            if (needsPos == false)
            {
                return -1;
            }

            if (Asserts.Enabled && !(posDocBufferUpto <= docBufferUpto))
                throw new InvalidOperationException("posDocBufferUpto<=docBufferUpto");
            if (posDocBufferUpto != docBufferUpto)
            {
                // First position we're reading on this doc
                AccumulatePendingPositions();
                position = 0;
                lastStartOffset = 0;
            }

            if (posBufferUpto == BlockSize)
            {
                RefillPositions();
                posBufferUpto = 0;
            }

            position += posDeltaBuffer[posBufferUpto];
            if (needsOffsetsOrPayloads)
            {
                AccumulatePayloadAndOffsets();
            }

            posBufferUpto++;
            posPendingCount--;
            return position;
        }

        public override int StartOffset
        {
            get
            {
                if (needsOffsets == false)
                {
                    return -1;
                }

                return startOffset;
            }
        }

        public override int EndOffset
        {
            get
            {
                if (needsOffsets == false)
                {
                    return -1;
                }

                return endOffset;
            }
        }

        public override BytesRef GetPayload()
        {
            if (needsPayloads == false || payloadLength == 0)
            {
                return null;
            }
            else
            {
                return payload;
            }
        }

        public override long Cost => docFreq;

        private readonly Impacts impacts;
        private sealed class AnonymousImpacts : Impacts
        {
            private readonly ByteArrayDataInput scratch = new ByteArrayDataInput();
            public override int NumLevels => this.pclass.indexHasFreq == false || this.pclass.level1LastDocID == NoMoreDocs ? 1 : 2;

            public override int GetDocIdUpTo(int level)
            {
                if (this.pclass.indexHasFreq == false)
                {
                    return NoMoreDocs;
                }

                if (level == 0)
                {
                    return this.pclass.level0LastDocID;
                }

                return level == 1 ? this.pclass.level1LastDocID : NoMoreDocs;
            }

            public override FreqAndNormBuffer GetImpacts(int level)
            {
                if (this.pclass.indexHasFreq == false)
                {
                    this.pclass.// Max freq is 1 since freqs are not indexed
                    impactBuffer.Size = 1;
                    this.pclass.impactBuffer.Freqs[0] = 1;
                    this.pclass.impactBuffer.Norms[0] = 1L;
                    return this.pclass.impactBuffer;
                }

                if (level == 0 && this.pclass.level0LastDocID != NoMoreDocs)
                {
                    return ReadImpacts(this.pclass.level0SerializedImpacts, this.pclass.impactBuffer);
                }

                if (level == 1)
                {
                    return ReadImpacts(this.pclass.level1SerializedImpacts, this.pclass.impactBuffer);
                }

                this.pclass.impactBuffer.Size = 1;
                this.pclass.impactBuffer.Freqs[0] = int.MaxValue;
                this.pclass.impactBuffer.Norms[0] = 1L;
                return this.pclass.impactBuffer;
            }

            private FreqAndNormBuffer ReadImpacts(BytesRef serialized, FreqAndNormBuffer impactBuffer)
            {
                var scratch = this.scratch;
                scratch.Reset(serialized.Bytes, 0, serialized.Length);
                Lucene104PostingsReader.ReadImpacts(scratch, impactBuffer);
                return impactBuffer;
            }

            private readonly BlockPostingsEnum pclass;
            public AnonymousImpacts(BlockPostingsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override Impacts GetImpacts()
        {
            if (Asserts.Enabled && !needsImpacts)
                throw new InvalidOperationException("needsImpacts");
            return impacts;
        }

        private readonly Lucene104PostingsReader pclass;
    }

    /// <seealso cref="Lucene104PostingsWriter.WriteVInt15(DataOutput, int)"/>
    internal static int ReadVInt15(DataInput @in)
    {
        short s = @in.ReadShort();
        if (s >= 0)
        {
            return s;
        }
        else
        {
            return (s & 0x7FFF) | (@in.ReadVInt() << 15);
        }
    }

    /// <seealso cref="Lucene104PostingsWriter.WriteVLong15(DataOutput, long)"/>
    internal static long ReadVLong15(DataInput @in)
    {
        short s = @in.ReadShort();
        if (s >= 0)
        {
            return s;
        }
        else
        {
            return (s & 0x7FFFL) | (@in.ReadVLong() << 15);
        }
    }

    private static void PrefetchPostings(IndexInput docIn, IntBlockTermState state)
    {
        // Singletons are inlined in the terms dict, nothing to prefetch
        if (Asserts.Enabled && !(state.DocFreq > 1))
            throw new InvalidOperationException("state.docFreq>1");
        if (docIn.FilePointer != state.DocStartFP)
        {
            // Don't prefetch if the input is already positioned at the right offset, which suggests that
            // the caller is streaming the entire inverted index (e.g. for merging), let the read-ahead
            // logic do its work instead. Note that this heuristic doesn't work for terms that have skip
            // data, since skip data is stored after the last term, but handling all terms that have <256
            // docs is a good start already.
            docIn.Prefetch(state.DocStartFP, 1);
        } // Note: we don't prefetch positions or offsets, which are less likely to be needed.
    }

    internal static FreqAndNormBuffer ReadImpacts(ByteArrayDataInput @in, FreqAndNormBuffer reuse)
    {
        int freq = 0;
        long norm = 0;
        int size = 0;
        while (@in.Position < @in.Length)
        {
            int freqDelta = @in.ReadVInt();
            if ((freqDelta & 0x01) != 0)
            {
                freq += 1 + (freqDelta >>> 1);
                try
                {
                    norm += 1 + @in.ReadZLong();
                }
                catch (IOException e)
                {
                    // cannot happen on a BADI
                    throw new Exception(nameof(IOException), e);
                }
            }
            else
            {
                freq += 1 + (freqDelta >>> 1);
                norm++;
            }

            reuse.Freqs[size] = freq;
            reuse.Norms[size] = norm;
            size++;
        }

        reuse.Size = size;
        return reuse;
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        if (docIn != null)
        {
            CodecUtil.ChecksumEntireFile(docIn, merge);
        }

        if (posIn != null)
        {
            CodecUtil.ChecksumEntireFile(posIn, merge);
        }

        if (payIn != null)
        {
            CodecUtil.ChecksumEntireFile(payIn, merge);
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(positions=" + (posIn != null) + ",payloads=" + (payIn != null) + ")";
    }
}
