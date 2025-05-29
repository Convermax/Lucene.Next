using static Org.Apache.Lucene.Codecs.Lucene912.ForUtil;
using static Org.Apache.Lucene.Codecs.Lucene912.Lucene912PostingsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene912;
public sealed class Lucene912PostingsReader : PostingsReaderBase
{
    internal static readonly VectorizationProvider VECTORIZATION_PROVIDER = VectorizationProvider.GetInstance();
    private readonly IndexInput docIn;
    private readonly IndexInput posIn;
    private readonly IndexInput payIn;
    private readonly int maxNumImpactsAtLevel0;
    private readonly int maxImpactNumBytesAtLevel0;
    private readonly int maxNumImpactsAtLevel1;
    private readonly int maxImpactNumBytesAtLevel1;
    private readonly int version;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene912PostingsReader(SegmentReadState state)
    {
        string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.META_EXTENSION);
        long expectedDocFileLength, expectedPosFileLength, expectedPayFileLength;
        Org.Apache.Lucene.Store.ChecksumIndexInput metaIn = null;
        bool success = false;
        try
        {
            metaIn = state.directory.OpenChecksumInput(metaName);
            version = CodecUtil.CheckIndexHeader(metaIn, META_CODEC, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            maxNumImpactsAtLevel0 = metaIn.ReadInt();
            maxImpactNumBytesAtLevel0 = metaIn.ReadInt();
            maxNumImpactsAtLevel1 = metaIn.ReadInt();
            maxImpactNumBytesAtLevel1 = metaIn.ReadInt();
            expectedDocFileLength = metaIn.ReadLong();
            if (state.fieldInfos.HasProx())
            {
                expectedPosFileLength = metaIn.ReadLong();
                if (state.fieldInfos.HasPayloads() || state.fieldInfos.HasOffsets())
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
            success = true;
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
                throw t;
            }
        }
        finally
        {
            if (success)
            {
                metaIn.Dispose();
            }
            else
            {
                IOUtils.CloseWhileHandlingException(metaIn);
            }
        }

        success = false;
        IndexInput docIn = null;
        IndexInput posIn = null;
        IndexInput payIn = null;
        string docName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.DOC_EXTENSION);
        try
        {
            // Postings have a forward-only access pattern, so pass ReadAdvice.NORMAL to perform
            // readahead.
            docIn = state.directory.OpenInput(docName, state.context.WithReadAdvice(ReadAdvice.NORMAL));
            CodecUtil.CheckIndexHeader(docIn, DOC_CODEC, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.RetrieveChecksum(docIn, expectedDocFileLength);
            if (state.fieldInfos.HasProx())
            {
                string proxName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.POS_EXTENSION);
                posIn = state.directory.OpenInput(proxName, state.context);
                CodecUtil.CheckIndexHeader(posIn, POS_CODEC, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                CodecUtil.RetrieveChecksum(posIn, expectedPosFileLength);
                if (state.fieldInfos.HasPayloads() || state.fieldInfos.HasOffsets())
                {
                    string payName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.PAY_EXTENSION);
                    payIn = state.directory.OpenInput(payName, state.context);
                    CodecUtil.CheckIndexHeader(payIn, PAY_CODEC, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                    CodecUtil.RetrieveChecksum(payIn, expectedPayFileLength);
                }
            }

            this.docIn = docIn;
            this.posIn = posIn;
            this.payIn = payIn;
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(docIn, posIn, payIn);
            }
        }
    }

    public override void Init(IndexInput termsIn, SegmentReadState state)
    {
        // Make sure we are talking to the matching postings writer
        CodecUtil.CheckIndexHeader(termsIn, TERMS_CODEC, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        int indexBlockSize = termsIn.ReadVInt();
        if (indexBlockSize != BLOCK_SIZE)
        {
            throw new InvalidOperationException("index-time BLOCK_SIZE (" + indexBlockSize + ") != read-time BLOCK_SIZE (" + BLOCK_SIZE + ")");
        }
    }

    internal static void PrefixSum(long[] buffer, int count, long @base)
    {
        buffer[0] += @base;
        for (int i = 1; i < count; ++i)
        {
            buffer[i] += buffer[i - 1];
        }
    }

    internal static int FindFirstGreater(long[] buffer, int target, int from)
    {
        for (int i = from; i < BLOCK_SIZE; ++i)
        {
            if (buffer[i] >= target)
            {
                return i;
            }
        }

        return BLOCK_SIZE;
    }

    public override BlockTermState NewTermState()
    {
        return new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
    }

    public override void Dispose()
    {
        IOUtils.Dispose(docIn, posIn, payIn);
    }

    public override void DecodeTerm(Org.Apache.Lucene.Store.DataInput @in, FieldInfo fieldInfo, BlockTermState _termState, bool absolute)
    {
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_termState);
        bool fieldHasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        bool fieldHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        bool fieldHasPayloads = fieldInfo.HasPayloads();
        if (absolute)
        {
            termState.docStartFP = 0;
            termState.posStartFP = 0;
            termState.payStartFP = 0;
        }

        long l = @in.ReadVLong();
        if ((l & 0x01) == 0)
        {
            termState.docStartFP += l >>> 1;
            if (termState.docFreq == 1)
            {
                termState.singletonDocID = @in.ReadVInt();
            }
            else
            {
                termState.singletonDocID = -1;
            }
        }
        else
        {
            if (!(absolute == false))
                Debug.Fail("absolute==false");
            if (!(termState.singletonDocID != -1))
                Debug.Fail("termState.singletonDocID!=-1");
            termState.singletonDocID += BitUtil.ZigZagDecode(l >>> 1);
        }

        if (fieldHasPositions)
        {
            termState.posStartFP += @in.ReadVLong();
            if (fieldHasOffsets || fieldHasPayloads)
            {
                termState.payStartFP += @in.ReadVLong();
            }

            if (termState.totalTermFreq > BLOCK_SIZE)
            {
                termState.lastPosBlockOffset = @in.ReadVLong();
            }
            else
            {
                termState.lastPosBlockOffset = -1;
            }
        }
    }

    public override PostingsEnum Postings(FieldInfo fieldInfo, BlockTermState termState, PostingsEnum reuse, int flags)
    {
        bool indexHasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        if (indexHasPositions == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS) == false)
        {
            BlockDocsEnum docsEnum;
            if (reuse is BlockDocsEnum)
            {
                docsEnum = (BlockDocsEnum)(reuse);
                if (!docsEnum.CanReuse(docIn, fieldInfo))
                {
                    docsEnum = new BlockDocsEnum(fieldInfo);
                }
            }
            else
            {
                docsEnum = new BlockDocsEnum(fieldInfo);
            }

            return docsEnum.Reset((Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(termState), flags);
        }
        else
        {
            EverythingEnum everythingEnum;
            if (reuse is EverythingEnum)
            {
                everythingEnum = (EverythingEnum)(reuse);
                if (!everythingEnum.CanReuse(docIn, fieldInfo))
                {
                    everythingEnum = new EverythingEnum(fieldInfo);
                }
            }
            else
            {
                everythingEnum = new EverythingEnum(fieldInfo);
            }

            return everythingEnum.Reset((Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(termState), flags);
        }
    }

    public override ImpactsEnum Impacts(FieldInfo fieldInfo, BlockTermState state, int flags)
    {
        bool indexHasFreqs = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
        bool indexHasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        if (state.docFreq >= BLOCK_SIZE && indexHasFreqs && (indexHasPositions == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS) == false))
        {
            return new BlockImpactsDocsEnum(fieldInfo, (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(state));
        }

        bool indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        bool indexHasPayloads = fieldInfo.HasPayloads();
        if (state.docFreq >= BLOCK_SIZE && indexHasPositions && (indexHasOffsets == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS) == false) && (indexHasPayloads == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS) == false))
        {
            return new BlockImpactsPostingsEnum(fieldInfo, (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(state));
        }

        return new SlowImpactsEnum(Postings(fieldInfo, state, null, flags));
    }

    internal sealed class BlockDocsEnum : PostingsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        internal readonly IndexInput startDocIn;
        internal IndexInput docIn;
        internal PostingDecodingUtil docInUtil;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsetsOrPayloads;
        // number of docs in this posting list
        private int docFreq;
        // sum of freqBuffer in this posting list (or docFreq when omitted)
        private long totalTermFreq;
        // number of docs in or before the current block
        private int docCountUpto;
        // doc we last read
        private int doc;
        // last doc ID of the previous block
        private long prevDocID;
        // level 0 skip data
        private int level0LastDocID;
        // level 1 skip data
        private int level1LastDocID;
        private long level1DocEndFP;
        private int level1DocCountUpto;
        // true if the caller actually needs frequencies
        private bool needsFreq;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        private long freqFP;
        public BlockDocsEnum(FieldInfo fieldInfo)
        {
            this.startDocIn = this.docIn;
            this.docIn = null;
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsetsOrPayloads = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0 || fieldInfo.HasPayloads();
            // We set the last element of docBuffer to NO_MORE_DOCS, it helps save conditionals in
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
        }

        public bool CanReuse(IndexInput docIn, FieldInfo fieldInfo)
        {
            return docIn == startDocIn && indexHasFreq == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0) && indexHasPos == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0) && indexHasOffsetsOrPayloads == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0 || fieldInfo.HasPayloads());
        }

        public PostingsEnum Reset(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState, int flags)
        {
            docFreq = termState.docFreq;
            totalTermFreq = indexHasFreq ? termState.totalTermFreq : docFreq;
            singletonDocID = termState.singletonDocID;
            if (docFreq > 1)
            {
                if (docIn == null)
                {
                    // lazy init
                    docIn = startDocIn.Clone();
                    docInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(docIn);
                }

                this.pclass.PrefetchPostings(docIn, termState);
            }

            doc = -1;
            this.needsFreq = PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS);
            if (indexHasFreq == false || needsFreq == false)
            {
                // Filling this buffer may not be cheap when doing primary key lookups, so we make sure to
                // not fill more than `docFreq` entries.
                DummyArrays.Fill(freqBuffer, 0, Math.Min(ForUtil.BLOCK_SIZE, docFreq), 1);
            }

            prevDocID = -1;
            docCountUpto = 0;
            level0LastDocID = -1;
            if (docFreq < LEVEL1_NUM_DOCS)
            {
                level1LastDocID = NO_MORE_DOCS;
                if (docFreq > 1)
                {
                    docIn.Seek(termState.docStartFP);
                }
            }
            else
            {
                level1LastDocID = -1;
                level1DocEndFP = termState.docStartFP;
            }

            level1DocCountUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            freqFP = -1;
            return this;
        }

        public override int Freq()
        {
            if (freqFP != -1)
            {
                docIn.Seek(freqFP);
                pforUtil.Decode(docInUtil, freqBuffer);
                freqFP = -1;
            }

            return (int)(freqBuffer[docBufferUpto - 1]);
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillFullBlock()
        {
            if (!(docFreq - docCountUpto >= BLOCK_SIZE))
                Debug.Fail("docFreq-docCountUpto>=BLOCK_SIZE");
            forDeltaUtil.DecodeAndPrefixSum(docInUtil, prevDocID, docBuffer);
            if (indexHasFreq)
            {
                if (needsFreq)
                {
                    freqFP = docIn.GetFilePointer();
                }

                pforUtil.Skip(docIn);
            }

            docCountUpto += BLOCK_SIZE;
            prevDocID = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
            if (!(docBuffer[BLOCK_SIZE] == NO_MORE_DOCS))
                Debug.Fail("docBuffer[BLOCK_SIZE]==NO_MORE_DOCS");
        }

        private void RefillRemainder()
        {
            int left = docFreq - docCountUpto;
            if (!(left >= 0))
                Debug.Fail("left>=0");
            if (!(left < BLOCK_SIZE))
                Debug.Fail("left<BLOCK_SIZE");
            if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                freqBuffer[0] = totalTermFreq;
                docBuffer[1] = NO_MORE_DOCS;
                docCountUpto++;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, needsFreq);
                PrefixSum(docBuffer, left, prevDocID);
                docBuffer[left] = NO_MORE_DOCS;
                docCountUpto += left;
            }

            docBufferUpto = 0;
            freqFP = -1;
        }

        private void SkipLevel1To(int target)
        {
            while (true)
            {
                prevDocID = level1LastDocID;
                level0LastDocID = level1LastDocID;
                docIn.Seek(level1DocEndFP);
                docCountUpto = level1DocCountUpto;
                level1DocCountUpto += LEVEL1_NUM_DOCS;
                if (docFreq - docCountUpto < LEVEL1_NUM_DOCS)
                {
                    level1LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }

                level1LastDocID += docIn.ReadVInt();
                level1DocEndFP = docIn.ReadVLong() + docIn.GetFilePointer();
                if (level1LastDocID >= target)
                {
                    if (indexHasFreq)
                    {
                        // skip impacts and pos skip data
                        docIn.SkipBytes(docIn.ReadShort());
                    }

                    break;
                }
            }
        }

        private void SkipLevel0To(int target)
        {
            while (true)
            {
                prevDocID = level0LastDocID;
                if (docFreq - docCountUpto >= BLOCK_SIZE)
                {
                    long skip0NumBytes = docIn.ReadVLong();
                    // end offset of skip data (before the actual data starts)
                    long skip0EndFP = docIn.GetFilePointer() + skip0NumBytes;
                    int docDelta = ReadVInt15(docIn);
                    level0LastDocID += docDelta;
                    if (target <= level0LastDocID)
                    {
                        docIn.Seek(skip0EndFP);
                        break;
                    }

                    // skip block
                    docIn.SkipBytes(ReadVLong15(docIn));
                    docCountUpto += BLOCK_SIZE;
                }
                else
                {
                    level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }
            }
        }

        private void MoveToNextLevel0Block()
        {
            if (doc == level1LastDocID)
            {
                // advance skip data on level 1
                SkipLevel1To(doc + 1);
            }

            prevDocID = level0LastDocID;
            if (docFreq - docCountUpto >= BLOCK_SIZE)
            {
                docIn.SkipBytes(docIn.ReadVLong());
                RefillFullBlock();
                level0LastDocID = (int)(docBuffer[BLOCK_SIZE - 1]);
            }
            else
            {
                level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                RefillRemainder();
            }
        }

        public override int NextDoc()
        {
            if (doc == level0LastDocID)
            {
                // advance skip data on level 0
                MoveToNextLevel0Block();
            }

            return this.doc = (int)(docBuffer[docBufferUpto++]);
        }

        public override int Advance(int target)
        {
            if (target > level0LastDocID)
            {
                if (target > level1LastDocID)
                {
                    // advance skip data on level 1
                    SkipLevel1To(target);
                }

                SkipLevel0To(target);
                if (docFreq - docCountUpto >= BLOCK_SIZE)
                {
                    RefillFullBlock();
                }
                else
                {
                    RefillRemainder();
                }
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            this.doc = (int)(docBuffer[next]);
            docBufferUpto = next + 1;
            return doc;
        }

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene912PostingsReader pclass;
    }

    internal sealed class EverythingEnum : PostingsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] posDeltaBuffer = new long[BLOCK_SIZE];
        private readonly long[] payloadLengthBuffer;
        private readonly long[] offsetStartDeltaBuffer;
        private readonly long[] offsetLengthBuffer;
        private byte[] payloadBytes;
        private int payloadByteUpto;
        private int payloadLength;
        private int lastStartOffset;
        private int startOffset;
        private int endOffset;
        private int docBufferUpto;
        private int posBufferUpto;
        internal readonly IndexInput startDocIn;
        internal IndexInput docIn;
        internal PostingDecodingUtil docInUtil;
        internal readonly IndexInput posIn;
        internal readonly PostingDecodingUtil posInUtil;
        internal readonly IndexInput payIn;
        internal readonly PostingDecodingUtil payInUtil;
        internal readonly BytesRef payload;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        internal readonly bool indexHasOffsetsOrPayloads;
        // number of docs in this posting list
        private int docFreq;
        // sum of freqBuffer in this posting list (or docFreq when omitted)
        private long totalTermFreq;
        // number of docs in or before the current block
        private int docCountUpto;
        // doc we last read
        private int doc;
        // last doc ID of the previous block
        private long prevDocID;
        // freq we last read
        private int freq;
        // current position
        private int position;
        // how many positions "behind" we are; nextPosition must
        // skip these to "catch up":
        private long posPendingCount;
        // Where this term's postings start in the .pos file:
        private long posTermStartFP;
        // Where this term's payloads/offsets start in the .pay
        // file:
        private long payTermStartFP;
        // File pointer where the last (vInt encoded) pos delta
        // block is.  We need this to know whether to bulk
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        // level 0 skip data
        private int level0LastDocID;
        private long level0PosEndFP;
        private int level0BlockPosUpto;
        private long level0PayEndFP;
        private int level0BlockPayUpto;
        // level 1 skip data
        private int level1LastDocID;
        private long level1DocEndFP;
        private int level1DocCountUpto;
        private long level1PosEndFP;
        private int level1BlockPosUpto;
        private long level1PayEndFP;
        private int level1BlockPayUpto;
        // true if we actually need offsets
        private bool needsOffsets;
        // true if we actually need payloads
        private bool needsPayloads;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        public EverythingEnum(FieldInfo fieldInfo)
        {
            this.startDocIn = this.docIn;
            this.docIn = null;
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            indexHasOffsetsOrPayloads = indexHasOffsets || indexHasPayloads;
            this.posIn = this.posIn.Clone();
            posInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(posIn);
            if (indexHasOffsetsOrPayloads)
            {
                this.payIn = this.payIn.Clone();
                payInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(payIn);
            }
            else
            {
                this.payIn = null;
                payInUtil = null;
            }

            if (indexHasOffsets)
            {
                offsetStartDeltaBuffer = new long[BLOCK_SIZE];
                offsetLengthBuffer = new long[BLOCK_SIZE];
            }
            else
            {
                offsetStartDeltaBuffer = null;
                offsetLengthBuffer = null;
                startOffset = -1;
                endOffset = -1;
            }

            if (indexHasPayloads)
            {
                payloadLengthBuffer = new long[BLOCK_SIZE];
                payloadBytes = new byte[128];
                payload = new BytesRef();
            }
            else
            {
                payloadLengthBuffer = null;
                payloadBytes = null;
                payload = null;
            }

            // We set the last element of docBuffer to NO_MORE_DOCS, it helps save conditionals in
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
        }

        public bool CanReuse(IndexInput docIn, FieldInfo fieldInfo)
        {
            return docIn == startDocIn && indexHasOffsets == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0) && indexHasPayloads == fieldInfo.HasPayloads();
        }

        public PostingsEnum Reset(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState, int flags)
        {
            docFreq = termState.docFreq;
            posTermStartFP = termState.posStartFP;
            payTermStartFP = termState.payStartFP;
            totalTermFreq = termState.totalTermFreq;
            singletonDocID = termState.singletonDocID;
            if (docFreq > 1)
            {
                if (docIn == null)
                {
                    // lazy init
                    docIn = startDocIn.Clone();
                    docInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(docIn);
                }

                this.pclass.PrefetchPostings(docIn, termState);
            }

            posIn.Seek(posTermStartFP);
            if (indexHasOffsetsOrPayloads)
            {
                payIn.Seek(payTermStartFP);
            }

            level1PosEndFP = posTermStartFP;
            level1PayEndFP = payTermStartFP;
            level0PosEndFP = posTermStartFP;
            level0PayEndFP = payTermStartFP;
            posPendingCount = 0;
            payloadByteUpto = 0;
            if (termState.totalTermFreq < BLOCK_SIZE)
            {
                lastPosBlockFP = posTermStartFP;
            }
            else if (termState.totalTermFreq == BLOCK_SIZE)
            {
                lastPosBlockFP = -1;
            }
            else
            {
                lastPosBlockFP = posTermStartFP + termState.lastPosBlockOffset;
            }

            this.needsOffsets = PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS);
            this.needsPayloads = PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS);
            doc = -1;
            prevDocID = -1;
            docCountUpto = 0;
            level0LastDocID = -1;
            if (docFreq < LEVEL1_NUM_DOCS)
            {
                level1LastDocID = NO_MORE_DOCS;
                if (docFreq > 1)
                {
                    docIn.Seek(termState.docStartFP);
                }
            }
            else
            {
                level1LastDocID = -1;
                level1DocEndFP = termState.docStartFP;
            }

            level1DocCountUpto = 0;
            level1BlockPosUpto = 0;
            level1BlockPayUpto = 0;
            level0BlockPosUpto = 0;
            level0BlockPayUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            posBufferUpto = BLOCK_SIZE;
            return this;
        }

        public override int Freq()
        {
            return freq;
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillDocs()
        {
            int left = docFreq - docCountUpto;
            if (!(left >= 0))
                Debug.Fail("left>=0");
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docInUtil, prevDocID, docBuffer);
                pforUtil.Decode(docInUtil, freqBuffer);
                docCountUpto += BLOCK_SIZE;
            }
            else if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                freqBuffer[0] = totalTermFreq;
                docBuffer[1] = NO_MORE_DOCS;
                docCountUpto++;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, true);
                PrefixSum(docBuffer, left, prevDocID);
                docBuffer[left] = NO_MORE_DOCS;
                docCountUpto += left;
            }

            prevDocID = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
            if (!(docBuffer[BLOCK_SIZE] == NO_MORE_DOCS))
                Debug.Fail("docBuffer[BLOCK_SIZE]==NO_MORE_DOCS");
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
                if (indexHasOffsetsOrPayloads)
                {
                    level0PayEndFP = level1PayEndFP;
                    level0BlockPayUpto = level1BlockPayUpto;
                }

                docCountUpto = level1DocCountUpto;
                level1DocCountUpto += LEVEL1_NUM_DOCS;
                if (docFreq - docCountUpto < LEVEL1_NUM_DOCS)
                {
                    level1LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }

                level1LastDocID += docIn.ReadVInt();
                long delta = docIn.ReadVLong();
                level1DocEndFP = delta + docIn.GetFilePointer();
                long skip1EndFP = docIn.ReadShort() + docIn.GetFilePointer();
                // impacts
                docIn.SkipBytes(docIn.ReadShort());
                level1PosEndFP += docIn.ReadVLong();
                level1BlockPosUpto = docIn.ReadByte();
                if (indexHasOffsetsOrPayloads)
                {
                    level1PayEndFP += docIn.ReadVLong();
                    level1BlockPayUpto = docIn.ReadVInt();
                }

                if (!(docIn.GetFilePointer() == skip1EndFP))
                    Debug.Fail("docIn.GetFilePointer()==skip1EndFP");
                if (level1LastDocID >= target)
                {
                    break;
                }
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
            if (!(docBufferUpto == BLOCK_SIZE))
                Debug.Fail("docBufferUpto==BLOCK_SIZE");
            if (level0PosEndFP >= posIn.GetFilePointer())
            {
                posIn.Seek(level0PosEndFP);
                posPendingCount = level0BlockPosUpto;
                if (indexHasOffsetsOrPayloads)
                {
                    if (!(level0PayEndFP >= payIn.GetFilePointer()))
                        Debug.Fail("level0PayEndFP>=payIn.GetFilePointer()");
                    payIn.Seek(level0PayEndFP);
                    payloadByteUpto = level0BlockPayUpto;
                }

                posBufferUpto = BLOCK_SIZE;
            }

            if (docFreq - docCountUpto >= BLOCK_SIZE)
            {
                // skip0 num bytes
                docIn.ReadVLong();
                int docDelta = ReadVInt15(docIn);
                level0LastDocID += docDelta;
                // block length
                ReadVLong15(docIn);
                // impacts
                docIn.SkipBytes(docIn.ReadVLong());
                level0PosEndFP += docIn.ReadVLong();
                level0BlockPosUpto = docIn.ReadByte();
                if (indexHasOffsetsOrPayloads)
                {
                    level0PayEndFP += docIn.ReadVLong();
                    level0BlockPayUpto = docIn.ReadVInt();
                }
            }
            else
            {
                level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
            }

            RefillDocs();
        }

        public override int NextDoc()
        {
            if (doc == level0LastDocID)
            {
                // advance level 0 skip data
                MoveToNextLevel0Block();
            }

            this.doc = (int)(docBuffer[docBufferUpto]);
            this.freq = (int)(freqBuffer[docBufferUpto]);
            docBufferUpto++;
            posPendingCount += freq;
            position = 0;
            lastStartOffset = 0;
            return doc;
        }

        private void SkipLevel0To(int target)
        {
            while (true)
            {
                prevDocID = level0LastDocID;
                // If nextBlockPosFP is less than the current FP, it means that the block of positions for
                // the first docs of the next block are already decoded. In this case we just accumulate
                // frequencies into posPendingCount instead of seeking backwards and decoding the same pos
                // block again.
                if (level0PosEndFP >= posIn.GetFilePointer())
                {
                    posIn.Seek(level0PosEndFP);
                    posPendingCount = level0BlockPosUpto;
                    if (indexHasOffsetsOrPayloads)
                    {
                        if (!(level0PayEndFP >= payIn.GetFilePointer()))
                            Debug.Fail("level0PayEndFP>=payIn.GetFilePointer()");
                        payIn.Seek(level0PayEndFP);
                        payloadByteUpto = level0BlockPayUpto;
                    }

                    posBufferUpto = BLOCK_SIZE;
                }
                else
                {
                    for (int i = docBufferUpto; i < BLOCK_SIZE; ++i)
                    {
                        posPendingCount += freqBuffer[i];
                    }
                }

                if (docFreq - docCountUpto >= BLOCK_SIZE)
                {
                    // skip0 num bytes
                    docIn.ReadVLong();
                    int docDelta = ReadVInt15(docIn);
                    level0LastDocID += docDelta;
                    long blockLength = ReadVLong15(docIn);
                    long blockEndFP = docIn.GetFilePointer() + blockLength;
                    // impacts
                    docIn.SkipBytes(docIn.ReadVLong());
                    level0PosEndFP += docIn.ReadVLong();
                    level0BlockPosUpto = docIn.ReadByte();
                    if (indexHasOffsetsOrPayloads)
                    {
                        level0PayEndFP += docIn.ReadVLong();
                        level0BlockPayUpto = docIn.ReadVInt();
                    }

                    if (target <= level0LastDocID)
                    {
                        break;
                    }

                    docIn.Seek(blockEndFP);
                    docCountUpto += BLOCK_SIZE;
                }
                else
                {
                    level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }
            }
        }

        public override int Advance(int target)
        {
            if (target > level0LastDocID)
            {
                if (target > level1LastDocID)
                {
                    // advance level 1 skip data
                    SkipLevel1To(target);
                }

                SkipLevel0To(target);
                RefillDocs();
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            for (int i = docBufferUpto; i <= next; ++i)
            {
                posPendingCount += freqBuffer[i];
            }

            this.freq = (int)(freqBuffer[next]);
            this.docBufferUpto = next + 1;
            position = 0;
            lastStartOffset = 0;
            return this.doc = (int)(docBuffer[next]);
        }

        private void SkipPositions()
        {
            // Skip positions now:
            long toSkip = posPendingCount - freq;
            int leftInBlock = BLOCK_SIZE - posBufferUpto;
            if (toSkip < leftInBlock)
            {
                int end = (int)((posBufferUpto + toSkip));
                if (indexHasPayloads)
                {
                    for (int i = posBufferUpto; i < end; ++i)
                    {
                        payloadByteUpto += payloadLengthBuffer[i];
                    }
                }

                posBufferUpto = end;
            }
            else
            {
                toSkip -= leftInBlock;
                while (toSkip >= BLOCK_SIZE)
                {
                    if (!(posIn.GetFilePointer() != lastPosBlockFP))
                        Debug.Fail("posIn.GetFilePointer()!=lastPosBlockFP");
                    pforUtil.Skip(posIn);
                    if (indexHasPayloads)
                    {
                        // Skip payloadLength block:
                        pforUtil.Skip(payIn);
                        // Skip payloadBytes block:
                        int numBytes = payIn.ReadVInt();
                        payIn.Seek(payIn.GetFilePointer() + numBytes);
                    }

                    if (indexHasOffsets)
                    {
                        pforUtil.Skip(payIn);
                        pforUtil.Skip(payIn);
                    }

                    toSkip -= BLOCK_SIZE;
                }

                RefillPositions();
                payloadByteUpto = 0;
                posBufferUpto = 0;
                int toSkipInt = (int)(toSkip);
                if (indexHasPayloads)
                {
                    for (int i = 0; i < toSkipInt; ++i)
                    {
                        payloadByteUpto += payloadLengthBuffer[i];
                    }
                }

                posBufferUpto = toSkipInt;
            }

            position = 0;
            lastStartOffset = 0;
        }

        private void RefillPositions()
        {
            if (posIn.GetFilePointer() == lastPosBlockFP)
            {
                int count = (int)((totalTermFreq % BLOCK_SIZE));
                int payloadLength = 0;
                int offsetLength = 0;
                payloadByteUpto = 0;
                for (int i = 0; i < count; i++)
                {
                    int code = posIn.ReadVInt();
                    if (indexHasPayloads)
                    {
                        if ((code & 1) != 0)
                        {
                            payloadLength = posIn.ReadVInt();
                        }

                        payloadLengthBuffer[i] = payloadLength;
                        posDeltaBuffer[i] = code >>> 1;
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
                        posDeltaBuffer[i] = code;
                    }

                    if (indexHasOffsets)
                    {
                        int deltaCode = posIn.ReadVInt();
                        if ((deltaCode & 1) != 0)
                        {
                            offsetLength = posIn.ReadVInt();
                        }

                        offsetStartDeltaBuffer[i] = deltaCode >>> 1;
                        offsetLengthBuffer[i] = offsetLength;
                    }
                }

                payloadByteUpto = 0;
            }
            else
            {
                pforUtil.Decode(posInUtil, posDeltaBuffer);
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
                    else
                    {
                        // this works, because when writing a vint block we always force the first length to be
                        // written
                        // skip over lengths
                        pforUtil.Skip(payIn);
                        // read length of payloadBytes
                        int numBytes = payIn.ReadVInt();
                        // skip over payloadBytes
                        payIn.Seek(payIn.GetFilePointer() + numBytes);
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
                    else
                    {
                        // this works, because when writing a vint block we always force the first length to be
                        // written
                        // skip over starts
                        pforUtil.Skip(payIn);
                        // skip over lengths
                        pforUtil.Skip(payIn);
                    }
                }
            }
        }

        public override int NextPosition()
        {
            if (!(posPendingCount > 0))
                Debug.Fail("posPendingCount>0");
            if (posPendingCount > freq)
            {
                SkipPositions();
                posPendingCount = freq;
            }

            if (posBufferUpto == BLOCK_SIZE)
            {
                RefillPositions();
                posBufferUpto = 0;
            }

            position += posDeltaBuffer[posBufferUpto];
            if (indexHasPayloads)
            {
                payloadLength = (int)(payloadLengthBuffer[posBufferUpto]);
                payload.bytes = payloadBytes;
                payload.offset = payloadByteUpto;
                payload.length = payloadLength;
                payloadByteUpto += payloadLength;
            }

            if (indexHasOffsets)
            {
                startOffset = lastStartOffset + (int)(offsetStartDeltaBuffer[posBufferUpto]);
                endOffset = startOffset + (int)(offsetLengthBuffer[posBufferUpto]);
                lastStartOffset = startOffset;
            }

            posBufferUpto++;
            posPendingCount--;
            return position;
        }

        public override int StartOffset()
        {
            return startOffset;
        }

        public override int EndOffset()
        {
            return endOffset;
        }

        public override BytesRef GetPayload()
        {
            if (payloadLength == 0)
            {
                return null;
            }
            else
            {
                return payload;
            }
        }

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene912PostingsReader pclass;
    }

    internal sealed class BlockImpactsDocsEnum : ImpactsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        internal readonly IndexInput startDocIn;
        internal readonly IndexInput docIn;
        internal readonly PostingDecodingUtil docInUtil;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsetsOrPayloads;
        // number of docs in this posting list
        private int docFreq;
        // number of docs in or before the current block
        private int docCountUpto;
        // doc we last read
        private int doc;
        // last doc ID of the previous block
        private long prevDocID;
        private long freqFP;
        // true if we shallow-advanced to a new block that we have not decoded yet
        private bool needsRefilling;
        // level 0 skip data
        private int level0LastDocID;
        private long level0DocEndFP;
        private readonly BytesRef level0SerializedImpacts;
        private readonly ByteArrayDataInput level0SerializedImpactsIn = new ByteArrayDataInput();
        private readonly MutableImpactList level0Impacts;
        // level 1 skip data
        private int level1LastDocID;
        private long level1DocEndFP;
        private int level1DocCountUpto;
        private readonly BytesRef level1SerializedImpacts;
        private readonly ByteArrayDataInput level1SerializedImpactsIn = new ByteArrayDataInput();
        private readonly MutableImpactList level1Impacts;
        public BlockImpactsDocsEnum(FieldInfo fieldInfo, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState)
        {
            this.startDocIn = this.docIn;
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsetsOrPayloads = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0 || fieldInfo.HasPayloads();
            // We set the last element of docBuffer to NO_MORE_DOCS, it helps save conditionals in
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
            docFreq = termState.docFreq;
            if (docFreq > 1)
            {
                docIn = startDocIn.Clone();
                docInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(docIn);
                this.pclass.PrefetchPostings(docIn, termState);
            }
            else
            {
                docIn = null;
                docInUtil = null;
            }

            doc = -1;
            if (indexHasFreq == false)
            {
                // Filling this buffer may not be cheap when doing primary key lookups, so we make sure to
                // not fill more than `docFreq` entries.
                DummyArrays.Fill(freqBuffer, 0, Math.Min(ForUtil.BLOCK_SIZE, docFreq), 1);
            }

            prevDocID = -1;
            docCountUpto = 0;
            level0LastDocID = -1;
            if (docFreq < LEVEL1_NUM_DOCS)
            {
                level1LastDocID = NO_MORE_DOCS;
                if (docFreq > 1)
                {
                    docIn.Seek(termState.docStartFP);
                }
            }
            else
            {
                level1LastDocID = -1;
                level1DocEndFP = termState.docStartFP;
            }

            level1DocCountUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            freqFP = -1;
            level0SerializedImpacts = new BytesRef(this.pclass.maxImpactNumBytesAtLevel0);
            level1SerializedImpacts = new BytesRef(this.pclass.maxImpactNumBytesAtLevel1);
            level0Impacts = new MutableImpactList(this.pclass.maxNumImpactsAtLevel0);
            level1Impacts = new MutableImpactList(this.pclass.maxNumImpactsAtLevel1);
        }

        public override int Freq()
        {
            if (freqFP != -1)
            {
                docIn.Seek(freqFP);
                pforUtil.Decode(docInUtil, freqBuffer);
                freqFP = -1;
            }

            return (int)(freqBuffer[docBufferUpto - 1]);
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillDocs()
        {
            int left = docFreq - docCountUpto;
            if (!(left >= 0))
                Debug.Fail("left>=0");
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docInUtil, prevDocID, docBuffer);
                if (indexHasFreq)
                {
                    freqFP = docIn.GetFilePointer();
                    pforUtil.Skip(docIn);
                }

                docCountUpto += BLOCK_SIZE;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, true);
                PrefixSum(docBuffer, left, prevDocID);
                docBuffer[left] = NO_MORE_DOCS;
                freqFP = -1;
                docCountUpto += left;
            }

            prevDocID = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
            if (!(docBuffer[BLOCK_SIZE] == NO_MORE_DOCS))
                Debug.Fail("docBuffer[BLOCK_SIZE]==NO_MORE_DOCS");
        }

        private void SkipLevel1To(int target)
        {
            while (true)
            {
                prevDocID = level1LastDocID;
                level0LastDocID = level1LastDocID;
                docIn.Seek(level1DocEndFP);
                docCountUpto = level1DocCountUpto;
                level1DocCountUpto += LEVEL1_NUM_DOCS;
                if (docFreq - docCountUpto < LEVEL1_NUM_DOCS)
                {
                    level1LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }

                level1LastDocID += docIn.ReadVInt();
                level1DocEndFP = docIn.ReadVLong() + docIn.GetFilePointer();
                if (level1LastDocID >= target)
                {
                    long skip1EndFP = docIn.ReadShort() + docIn.GetFilePointer();
                    int numImpactBytes = docIn.ReadShort();
                    docIn.ReadBytes(level1SerializedImpacts.bytes, 0, numImpactBytes);
                    level1SerializedImpacts.length = numImpactBytes;
                    if (!(indexHasPos || docIn.GetFilePointer() == skip1EndFP))
                        Debug.Fail("indexHasPos||docIn.GetFilePointer()==skip1EndFP");
                    docIn.Seek(skip1EndFP);
                    break;
                }
            }
        }

        private void SkipLevel0To(int target)
        {
            while (true)
            {
                prevDocID = level0LastDocID;
                if (docFreq - docCountUpto >= BLOCK_SIZE)
                {
                    long skip0NumBytes = docIn.ReadVLong();
                    // end offset of skip data (before the actual data starts)
                    long skip0End = docIn.GetFilePointer() + skip0NumBytes;
                    int docDelta = ReadVInt15(docIn);
                    long blockLength = ReadVLong15(docIn);
                    level0LastDocID += docDelta;
                    if (target <= level0LastDocID)
                    {
                        level0DocEndFP = docIn.GetFilePointer() + blockLength;
                        int numImpactBytes = docIn.ReadVInt();
                        docIn.ReadBytes(level0SerializedImpacts.bytes, 0, numImpactBytes);
                        level0SerializedImpacts.length = numImpactBytes;
                        docIn.Seek(skip0End);
                        break;
                    }

                    // skip block
                    docIn.SkipBytes(blockLength);
                    docCountUpto += BLOCK_SIZE;
                }
                else
                {
                    level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }
            }
        }

        public override void AdvanceShallow(int target)
        {
            if (target > level0LastDocID)
            {
                // advance skip data on level 0
                if (target > level1LastDocID)
                {
                    // advance skip data on level 1
                    SkipLevel1To(target);
                }
                else if (needsRefilling)
                {
                    docIn.Seek(level0DocEndFP);
                    docCountUpto += BLOCK_SIZE;
                }

                SkipLevel0To(target);
                needsRefilling = true;
            }
        }

        private void MoveToNextLevel0Block()
        {
            if (doc == level1LastDocID)
            {
                SkipLevel1To(doc + 1);
            }
            else if (needsRefilling)
            {
                docIn.Seek(level0DocEndFP);
                docCountUpto += BLOCK_SIZE;
            }

            prevDocID = level0LastDocID;
            if (docFreq - docCountUpto >= BLOCK_SIZE)
            {
                // skip len
                long skip0Len = docIn.ReadVLong();
                long skip0End = docIn.GetFilePointer() + skip0Len;
                int docDelta = ReadVInt15(docIn);
                long blockLength = ReadVLong15(docIn);
                level0LastDocID += docDelta;
                level0DocEndFP = docIn.GetFilePointer() + blockLength;
                int numImpactBytes = docIn.ReadVInt();
                docIn.ReadBytes(level0SerializedImpacts.bytes, 0, numImpactBytes);
                level0SerializedImpacts.length = numImpactBytes;
                docIn.Seek(skip0End);
            }
            else
            {
                level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
            }

            RefillDocs();
            needsRefilling = false;
        }

        public override int NextDoc()
        {
            if (doc == level0LastDocID)
            {
                MoveToNextLevel0Block();
            }
            else if (needsRefilling)
            {
                RefillDocs();
                needsRefilling = false;
            }

            return this.doc = (int)(docBuffer[docBufferUpto++]);
        }

        public override int Advance(int target)
        {
            if (target > level0LastDocID || needsRefilling)
            {
                AdvanceShallow(target);
                RefillDocs();
                needsRefilling = false;
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            this.doc = (int)(docBuffer[next]);
            docBufferUpto = next + 1;
            return doc;
        }

        public override Impacts GetImpacts()
        {
            return new AnonymousImpacts(this);
        }

        private sealed class AnonymousImpacts : Impacts
        {
            public override int NumLevels()
            {
                int numLevels = 0;
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    numLevels++;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    numLevels++;
                }

                if (numLevels == 0)
                {
                    numLevels++;
                }

                return numLevels;
            }

            public override int GetDocIdUpTo(int level)
            {
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        return this.pclass.level0LastDocID;
                    }

                    level--;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        return this.pclass.level1LastDocID;
                    }

                    level--;
                }

                return NO_MORE_DOCS;
            }

            public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
            {
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        this.pclass.level0SerializedImpactsIn.Reset(this.pclass.level0SerializedImpacts.bytes, 0, this.pclass.level0SerializedImpacts.length);
                        ReadImpacts(this.pclass.level0SerializedImpactsIn, this.pclass.level0Impacts);
                        return this.pclass.level0Impacts;
                    }

                    level--;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        this.pclass.level1SerializedImpactsIn.Reset(this.pclass.level1SerializedImpacts.bytes, 0, this.pclass.level1SerializedImpacts.length);
                        ReadImpacts(this.pclass.level1SerializedImpactsIn, this.pclass.level1Impacts);
                        return this.pclass.level1Impacts;
                    }

                    level--;
                }

                return Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L));
            }

            private readonly BlockImpactsDocsEnum pclass;
            public AnonymousImpacts(BlockImpactsDocsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene912PostingsReader pclass;
    }

    internal sealed class BlockImpactsPostingsEnum : ImpactsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private readonly long[] posDeltaBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        private int posBufferUpto;
        internal readonly IndexInput startDocIn;
        internal readonly IndexInput docIn;
        internal readonly PostingDecodingUtil docInUtil;
        internal readonly IndexInput posIn;
        internal readonly PostingDecodingUtil posInUtil;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        internal readonly bool indexHasOffsetsOrPayloads;
        // number of docs in this posting list
        private int docFreq;
        // sum of freqBuffer in this posting list (or docFreq when omitted)
        private long totalTermFreq;
        // number of docs in or before the current block
        private int docCountUpto;
        // doc we last read
        private int doc;
        // last doc ID of the previous block
        private long prevDocID;
        // freq we last read
        private int freq;
        // current position
        private int position;
        // how many positions "behind" we are; nextPosition must
        // skip these to "catch up":
        private long posPendingCount;
        // Where this term's postings start in the .pos file:
        private long posTermStartFP;
        // File pointer where the last (vInt encoded) pos delta
        // block is.  We need this to know whether to bulk
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        // true if we shallow-advanced to a new block that we have not decoded yet
        private bool needsRefilling;
        // level 0 skip data
        private int level0LastDocID;
        private long level0DocEndFP;
        private long level0PosEndFP;
        private int level0BlockPosUpto;
        private readonly BytesRefBuilder level0SerializedImpacts = new BytesRefBuilder();
        private readonly ByteArrayDataInput level0SerializedImpactsIn = new ByteArrayDataInput();
        private readonly MutableImpactList level0Impacts;
        // level 1 skip data
        private int level1LastDocID;
        private long level1DocEndFP;
        private int level1DocCountUpto;
        private long level1PosEndFP;
        private int level1BlockPosUpto;
        private readonly BytesRefBuilder level1SerializedImpacts = new BytesRefBuilder();
        private readonly ByteArrayDataInput level1SerializedImpactsIn = new ByteArrayDataInput();
        private readonly MutableImpactList level1Impacts;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        public BlockImpactsPostingsEnum(FieldInfo fieldInfo, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState)
        {
            this.startDocIn = this.docIn;
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            indexHasOffsetsOrPayloads = indexHasOffsets || indexHasPayloads;
            this.posIn = this.posIn.Clone();
            posInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(posIn);
            // We set the last element of docBuffer to NO_MORE_DOCS, it helps save conditionals in
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
            docFreq = termState.docFreq;
            posTermStartFP = termState.posStartFP;
            totalTermFreq = termState.totalTermFreq;
            singletonDocID = termState.singletonDocID;
            if (docFreq > 1)
            {
                docIn = startDocIn.Clone();
                docInUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(docIn);
                this.pclass.PrefetchPostings(docIn, termState);
            }
            else
            {
                docIn = null;
                docInUtil = null;
            }

            posIn.Seek(posTermStartFP);
            level1PosEndFP = posTermStartFP;
            level0PosEndFP = posTermStartFP;
            posPendingCount = 0;
            if (termState.totalTermFreq < BLOCK_SIZE)
            {
                lastPosBlockFP = posTermStartFP;
            }
            else if (termState.totalTermFreq == BLOCK_SIZE)
            {
                lastPosBlockFP = -1;
            }
            else
            {
                lastPosBlockFP = posTermStartFP + termState.lastPosBlockOffset;
            }

            doc = -1;
            prevDocID = -1;
            docCountUpto = 0;
            level0LastDocID = -1;
            if (docFreq < LEVEL1_NUM_DOCS)
            {
                level1LastDocID = NO_MORE_DOCS;
                if (docFreq > 1)
                {
                    docIn.Seek(termState.docStartFP);
                }
            }
            else
            {
                level1LastDocID = -1;
                level1DocEndFP = termState.docStartFP;
            }

            level1DocCountUpto = 0;
            level1BlockPosUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            posBufferUpto = BLOCK_SIZE;
            level0SerializedImpacts.GrowNoCopy(this.pclass.maxImpactNumBytesAtLevel0);
            level1SerializedImpacts.GrowNoCopy(this.pclass.maxImpactNumBytesAtLevel1);
            level0Impacts = new MutableImpactList(this.pclass.maxNumImpactsAtLevel0);
            level1Impacts = new MutableImpactList(this.pclass.maxNumImpactsAtLevel1);
        }

        public override int Freq()
        {
            return freq;
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillDocs()
        {
            int left = docFreq - docCountUpto;
            if (!(left >= 0))
                Debug.Fail("left>=0");
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docInUtil, prevDocID, docBuffer);
                pforUtil.Decode(docInUtil, freqBuffer);
                docCountUpto += BLOCK_SIZE;
            }
            else if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                freqBuffer[0] = totalTermFreq;
                docBuffer[1] = NO_MORE_DOCS;
                docCountUpto++;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, true);
                PrefixSum(docBuffer, left, prevDocID);
                docBuffer[left] = NO_MORE_DOCS;
                docCountUpto += left;
            }

            prevDocID = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
            if (!(docBuffer[BLOCK_SIZE] == NO_MORE_DOCS))
                Debug.Fail("docBuffer[BLOCK_SIZE]==NO_MORE_DOCS");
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
                docCountUpto = level1DocCountUpto;
                level1DocCountUpto += LEVEL1_NUM_DOCS;
                if (docFreq - docCountUpto < LEVEL1_NUM_DOCS)
                {
                    level1LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }

                level1LastDocID += docIn.ReadVInt();
                level1DocEndFP = docIn.ReadVLong() + docIn.GetFilePointer();
                long skip1EndFP = docIn.ReadShort() + docIn.GetFilePointer();
                int numImpactBytes = docIn.ReadShort();
                if (level1LastDocID >= target)
                {
                    docIn.ReadBytes(level1SerializedImpacts.Bytes(), 0, numImpactBytes);
                    level1SerializedImpacts.SetLength(numImpactBytes);
                }
                else
                {
                    docIn.SkipBytes(numImpactBytes);
                }

                level1PosEndFP += docIn.ReadVLong();
                level1BlockPosUpto = docIn.ReadByte();
                if (!(indexHasOffsetsOrPayloads || docIn.GetFilePointer() == skip1EndFP))
                    Debug.Fail("indexHasOffsetsOrPayloads||docIn.GetFilePointer()==skip1EndFP");
                if (level1LastDocID >= target)
                {
                    docIn.Seek(skip1EndFP);
                    break;
                }
            }
        }

        private void SkipLevel0To(int target)
        {
            while (true)
            {
                prevDocID = level0LastDocID;
                // If nextBlockPosFP is less than the current FP, it means that the block of positions for
                // the first docs of the next block are already decoded. In this case we just accumulate
                // frequencies into posPendingCount instead of seeking backwards and decoding the same pos
                // block again.
                if (level0PosEndFP >= posIn.GetFilePointer())
                {
                    posIn.Seek(level0PosEndFP);
                    posPendingCount = level0BlockPosUpto;
                    posBufferUpto = BLOCK_SIZE;
                }
                else
                {
                    for (int i = docBufferUpto; i < BLOCK_SIZE; ++i)
                    {
                        posPendingCount += freqBuffer[i];
                    }
                }

                if (docFreq - docCountUpto >= BLOCK_SIZE)
                {
                    // skip0 num bytes
                    docIn.ReadVLong();
                    int docDelta = ReadVInt15(docIn);
                    long blockLength = ReadVLong15(docIn);
                    level0DocEndFP = docIn.GetFilePointer() + blockLength;
                    level0LastDocID += docDelta;
                    if (target <= level0LastDocID)
                    {
                        int numImpactBytes = docIn.ReadVInt();
                        docIn.ReadBytes(level0SerializedImpacts.Bytes(), 0, numImpactBytes);
                        level0SerializedImpacts.SetLength(numImpactBytes);
                        level0PosEndFP += docIn.ReadVLong();
                        level0BlockPosUpto = docIn.ReadByte();
                        if (indexHasOffsetsOrPayloads)
                        {
                            // pay fp delta
                            docIn.ReadVLong();
                            // pay upto
                            docIn.ReadVInt();
                        }

                        break;
                    }

                    // skip block
                    // impacts
                    docIn.SkipBytes(docIn.ReadVLong());
                    level0PosEndFP += docIn.ReadVLong();
                    level0BlockPosUpto = docIn.ReadVInt();
                    docIn.Seek(level0DocEndFP);
                    docCountUpto += BLOCK_SIZE;
                }
                else
                {
                    level0LastDocID = DocIdSetIterator.NO_MORE_DOCS;
                    break;
                }
            }
        }

        public override void AdvanceShallow(int target)
        {
            if (target > level0LastDocID)
            {
                if (target > level1LastDocID)
                {
                    // advance skip data on level 1
                    SkipLevel1To(target);
                }
                else if (needsRefilling)
                {
                    docIn.Seek(level0DocEndFP);
                    docCountUpto += BLOCK_SIZE;
                }

                SkipLevel0To(target);
                needsRefilling = true;
            }
        }

        public override Impacts GetImpacts()
        {
            return new AnonymousImpacts1(this);
        }

        private sealed class AnonymousImpacts1 : Impacts
        {
            public override int NumLevels()
            {
                int numLevels = 0;
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    numLevels++;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    numLevels++;
                }

                if (numLevels == 0)
                {
                    numLevels++;
                }

                return numLevels;
            }

            public override int GetDocIdUpTo(int level)
            {
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        return this.pclass.level0LastDocID;
                    }

                    level--;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        return this.pclass.level1LastDocID;
                    }

                    level--;
                }

                return NO_MORE_DOCS;
            }

            public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
            {
                if (this.pclass.level0LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        this.pclass.level0SerializedImpactsIn.Reset(this.pclass.level0SerializedImpacts.Bytes(), 0, this.pclass.level0SerializedImpacts.Length());
                        ReadImpacts(this.pclass.level0SerializedImpactsIn, this.pclass.level0Impacts);
                        return this.pclass.level0Impacts;
                    }

                    level--;
                }

                if (this.pclass.level1LastDocID != NO_MORE_DOCS)
                {
                    if (level == 0)
                    {
                        this.pclass.level1SerializedImpactsIn.Reset(this.pclass.level1SerializedImpacts.Bytes(), 0, this.pclass.level1SerializedImpacts.Length());
                        ReadImpacts(this.pclass.level1SerializedImpactsIn, this.pclass.level1Impacts);
                        return this.pclass.level1Impacts;
                    }

                    level--;
                }

                return Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L));
            }

            private readonly BlockImpactsPostingsEnum pclass;
            public AnonymousImpacts1(BlockImpactsPostingsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override int NextDoc()
        {
            AdvanceShallow(doc + 1);
            if (needsRefilling)
            {
                RefillDocs();
                needsRefilling = false;
            }

            doc = (int)(docBuffer[docBufferUpto]);
            freq = (int)(freqBuffer[docBufferUpto]);
            posPendingCount += freq;
            docBufferUpto++;
            position = 0;
            return this.doc;
        }

        public override int Advance(int target)
        {
            AdvanceShallow(target);
            if (needsRefilling)
            {
                RefillDocs();
                needsRefilling = false;
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            for (int i = docBufferUpto; i <= next; ++i)
            {
                posPendingCount += freqBuffer[i];
            }

            freq = (int)(freqBuffer[next]);
            docBufferUpto = next + 1;
            position = 0;
            return this.doc = (int)(docBuffer[next]);
        }

        private void SkipPositions()
        {
            // Skip positions now:
            long toSkip = posPendingCount - freq;
            int leftInBlock = BLOCK_SIZE - posBufferUpto;
            if (toSkip < leftInBlock)
            {
                posBufferUpto += toSkip;
            }
            else
            {
                toSkip -= leftInBlock;
                while (toSkip >= BLOCK_SIZE)
                {
                    if (!(posIn.GetFilePointer() != lastPosBlockFP))
                        Debug.Fail("posIn.GetFilePointer()!=lastPosBlockFP");
                    pforUtil.Skip(posIn);
                    toSkip -= BLOCK_SIZE;
                }

                RefillPositions();
                posBufferUpto = (int)(toSkip);
            }

            position = 0;
        }

        private void RefillPositions()
        {
            if (posIn.GetFilePointer() == lastPosBlockFP)
            {
                int count = (int)((totalTermFreq % BLOCK_SIZE));
                int payloadLength = 0;
                for (int i = 0; i < count; i++)
                {
                    int code = posIn.ReadVInt();
                    if (indexHasPayloads)
                    {
                        if ((code & 1) != 0)
                        {
                            payloadLength = posIn.ReadVInt();
                        }

                        posDeltaBuffer[i] = code >>> 1;
                        if (payloadLength != 0)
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
                            // offset length
                            posIn.ReadVInt();
                        }
                    }
                }
            }
            else
            {
                pforUtil.Decode(posInUtil, posDeltaBuffer);
            }
        }

        public override int NextPosition()
        {
            if (!(posPendingCount > 0))
                Debug.Fail("posPendingCount>0");
            if (posPendingCount > freq)
            {
                SkipPositions();
                posPendingCount = freq;
            }

            if (posBufferUpto == BLOCK_SIZE)
            {
                RefillPositions();
                posBufferUpto = 0;
            }

            position += posDeltaBuffer[posBufferUpto];
            posBufferUpto++;
            posPendingCount--;
            return position;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene912PostingsReader pclass;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeLucene912PostingsWriter#writeVInt15(org.apache.lucene.store.DataOutput, int)</remarks>
    internal static int ReadVInt15(Org.Apache.Lucene.Store.DataInput @in)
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

    /// <summary>
    /// </summary>
    /// <remarks>@seeLucene912PostingsWriter#writeVLong15(org.apache.lucene.store.DataOutput, long)</remarks>
    internal static long ReadVLong15(Org.Apache.Lucene.Store.DataInput @in)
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

    private void PrefetchPostings(IndexInput docIn, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state)
    {
        // Singletons are inlined in the terms dict, nothing to prefetch
        if (!(state.docFreq > 1))
            Debug.Fail("state.docFreq>1");
        if (docIn.GetFilePointer() != state.docStartFP)
        {
            // Don't prefetch if the input is already positioned at the right offset, which suggests that
            // the caller is streaming the entire inverted index (e.g. for merging), let the read-ahead
            // logic do its work instead. Note that this heuristic doesn't work for terms that have skip
            // data, since skip data is stored after the last term, but handling all terms that have <128
            // docs is a good start already.
            docIn.Prefetch(state.docStartFP, 1);
        } // Note: we don't prefetch positions or offsets, which are less likely to be needed.
    }

    internal class MutableImpactList : AbstractList<Org.Apache.Lucene.Index.Impact>, RandomAccess
    {
        internal int length;
        internal readonly Org.Apache.Lucene.Index.Impact[] impacts;
        internal MutableImpactList(int capacity)
        {
            impacts = new Org.Apache.Lucene.Index.Impact[capacity];
            for (int i = 0; i < capacity; ++i)
            {
                impacts[i] = new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L);
            }
        }

        public virtual Org.Apache.Lucene.Index.Impact Get(int index)
        {
            return impacts[index];
        }

        public virtual int Size()
        {
            return length;
        }
    }

    internal static MutableImpactList ReadImpacts(ByteArrayDataInput @in, MutableImpactList reuse)
    {
        int freq = 0;
        long norm = 0;
        int length = 0;
        while (@in.GetPosition() < @in.Length())
        {
            int freqDelta = @in.ReadVInt();
            if ((freqDelta & 0x01) != 0)
            {
                freq += 1 + (freqDelta >>> 1);
                try
                {
                    norm += 1 + @in.ReadZLong();
                }
                catch (System.IO.IOException e)
                {
                    // cannot happen on a BADI
                    throw new Exception(e);
                }
            }
            else
            {
                freq += 1 + (freqDelta >>> 1);
                norm++;
            }

            Org.Apache.Lucene.Index.Impact impact = reuse.impacts[length];
            impact.freq = freq;
            impact.norm = norm;
            length++;
        }

        reuse.length = length;
        return reuse;
    }

    public override void CheckIntegrity()
    {
        if (docIn != null)
        {
            CodecUtil.ChecksumEntireFile(docIn);
        }

        if (posIn != null)
        {
            CodecUtil.ChecksumEntireFile(posIn);
        }

        if (payIn != null)
        {
            CodecUtil.ChecksumEntireFile(payIn);
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(positions=" + (posIn != null) + ",payloads=" + (payIn != null) + ")";
    }
}