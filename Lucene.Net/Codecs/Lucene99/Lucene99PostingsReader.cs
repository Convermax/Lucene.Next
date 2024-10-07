using static Org.Apache.Lucene.Codecs.Lucene99.ForUtil;
using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99PostingsReader : PostingsReaderBase
{
    /// <summary>
    /// Maximum byte size of a postings list to be fully prefetched.
    /// </summary>
    private static readonly int MAX_POSTINGS_SIZE_FOR_FULL_PREFETCH = 16384;
    private readonly IndexInput docIn;
    private readonly IndexInput posIn;
    private readonly IndexInput payIn;
    private readonly int version;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene99PostingsReader(SegmentReadState state)
    {
        bool success = false;
        IndexInput docIn = null;
        IndexInput posIn = null;
        IndexInput payIn = null;
        string docName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.DOC_EXTENSION);
        try
        {
            // readahead.
            docIn = state.directory.OpenInput(docName, state.context.WithReadAdvice(ReadAdvice.NORMAL));
            version = CodecUtil.CheckIndexHeader(docIn, DOC_CODEC, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.RetrieveChecksum(docIn);
            if (state.fieldInfos.HasProx())
            {
                string proxName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.POS_EXTENSION);
                posIn = state.directory.OpenInput(proxName, state.context);
                CodecUtil.CheckIndexHeader(posIn, POS_CODEC, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                CodecUtil.RetrieveChecksum(posIn);
                if (state.fieldInfos.HasPayloads() || state.fieldInfos.HasOffsets())
                {
                    string payName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.PAY_EXTENSION);
                    payIn = state.directory.OpenInput(payName, state.context);
                    CodecUtil.CheckIndexHeader(payIn, PAY_CODEC, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                    CodecUtil.RetrieveChecksum(payIn);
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

        if (termState.docFreq > BLOCK_SIZE)
        {
            termState.skipOffset = @in.ReadVLong();
        }
        else
        {
            termState.skipOffset = -1;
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
        if (state.docFreq <= BLOCK_SIZE)
        {
            // no skip data
            return new SlowImpactsEnum(Postings(fieldInfo, state, null, flags));
        }

        bool indexHasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        bool indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        bool indexHasPayloads = fieldInfo.HasPayloads();
        if (indexHasPositions == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS) == false)
        {
            return new BlockImpactsDocsEnum(fieldInfo, (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(state));
        }

        if (indexHasPositions && PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS) && (indexHasOffsets == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS) == false) && (indexHasPayloads == false || PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS) == false))
        {
            return new BlockImpactsPostingsEnum(fieldInfo, (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(state));
        }

        return new BlockImpactsEverythingEnum(fieldInfo, (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(state), flags);
    }

    internal sealed class BlockDocsEnum : PostingsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil(forUtil);
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        private Lucene99SkipReader skipper;
        private bool skipped;
        private bool prefetchedSkipData;
        internal readonly IndexInput startDocIn;
        internal IndexInput docIn;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        // number of docs in this posting list
        private int docFreq;
        // sum of freqBuffer in this posting list (or docFreq when omitted)
        private long totalTermFreq;
        // number of docs in or before the current block
        private int blockUpto;
        // doc we last read
        private int doc;
        // accumulator for doc deltas
        private long accum;
        // Where this term's postings start in the .doc file:
        private long docTermStartFP;
        // no skip data for this term):
        private long skipOffset;
        // target docID is not larger than this
        private int nextSkipDoc;
        // true if the caller actually needs frequencies
        private bool needsFreq;
        // (needsFreq=false)
        private bool isFreqsRead;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        public BlockDocsEnum(FieldInfo fieldInfo)
        {
            this.startDocIn = this.docIn;
            this.docIn = null;
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
        }

        public bool CanReuse(IndexInput docIn, FieldInfo fieldInfo)
        {
            return docIn == startDocIn && indexHasFreq == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0) && indexHasPos == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0) && indexHasPayloads == fieldInfo.HasPayloads();
        }

        public PostingsEnum Reset(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState, int flags)
        {
            docFreq = termState.docFreq;
            totalTermFreq = indexHasFreq ? termState.totalTermFreq : docFreq;
            docTermStartFP = termState.docStartFP;
            skipOffset = termState.skipOffset;
            singletonDocID = termState.singletonDocID;
            if (docFreq > 1)
            {
                if (docIn == null)
                {
                    // lazy init
                    docIn = startDocIn.Clone();
                }

                this.pclass.SeekAndPrefetchPostings(docIn, termState);
            }

            doc = -1;
            this.needsFreq = PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS);
            this.isFreqsRead = true;
            if (indexHasFreq == false || needsFreq == false)
            {
                // not fill more than `docFreq` entries.
                DummyArrays.Fill(freqBuffer, 0, Math.Min(ForUtil.BLOCK_SIZE, docFreq), 1);
            }

            accum = 0;
            blockUpto = 0;
            // we won't skip if target is found in first block
            nextSkipDoc = BLOCK_SIZE - 1;
            docBufferUpto = BLOCK_SIZE;
            skipped = false;
            prefetchedSkipData = false;
            return this;
        }

        public override int Freq()
        {
            if (isFreqsRead == false)
            {
                // read freqBuffer for this block
                pforUtil.Decode(docIn, freqBuffer);
                isFreqsRead = true;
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
            // after it
            if (isFreqsRead == false)
            {
                pforUtil.Skip(docIn);
                isFreqsRead = true;
            }

            int left = docFreq - blockUpto;
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docIn, accum, docBuffer);
                if (indexHasFreq)
                {
                    if (needsFreq)
                    {
                        isFreqsRead = false;
                    }
                    else
                    {
                        // skip over freqBuffer if we don't need them at all
                        pforUtil.Skip(docIn);
                    }
                }

                blockUpto += BLOCK_SIZE;
            }
            else if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                freqBuffer[0] = totalTermFreq;
                docBuffer[1] = NO_MORE_DOCS;
                blockUpto++;
            }
            else
            {
                // Read vInts:
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, needsFreq);
                PrefixSum(docBuffer, left, accum);
                docBuffer[left] = NO_MORE_DOCS;
                blockUpto += left;
            }

            accum = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
        }

        public override int NextDoc()
        {
            if (docBufferUpto == BLOCK_SIZE)
            {
                // we don't need to load freqBuffer for now (will be loaded later if
                RefillDocs();
            }

            doc = (int)(docBuffer[docBufferUpto]);
            docBufferUpto++;
            return doc;
        }

        public override int Advance(int target)
        {
            // we don't need to skip if target is buffered already
            if (docFreq > BLOCK_SIZE)
            {
                if (target <= nextSkipDoc)
                {
                    // prefetch skip data in the background.
                    if (prefetchedSkipData == false)
                    {
                        this.pclass.PrefetchSkipData(docIn, docTermStartFP, skipOffset);
                        prefetchedSkipData = true;
                    }
                }
                else
                {
                    if (skipper == null)
                    {
                        // Lazy init: first time this enum has ever been used for skipping
                        skipper = new Lucene99SkipReader(docIn.Clone(), MAX_SKIP_LEVELS, indexHasPos, indexHasOffsets, indexHasPayloads);
                    }

                    if (!skipped)
                    {
                        // since reset() was called; load the skip data:
                        skipper.Init(docTermStartFP + skipOffset, docTermStartFP, 0, 0, docFreq);
                        skipped = true;
                    }

                    // is a little different from MultiLevelSkipListReader
                    int newDocUpto = skipper.SkipTo(target) + 1;
                    if (newDocUpto >= blockUpto)
                    {
                        blockUpto = newDocUpto;
                        // Force to read next block
                        docBufferUpto = BLOCK_SIZE;
                        // actually, this is just lastSkipEntry
                        accum = skipper.GetDoc();
                        // now point to the block we want to search
                        docIn.Seek(skipper.GetDocPointer());
                        // as we have already positioned docIn where in needs to be.
                        isFreqsRead = true;
                    }

                    // foresee whether skipper is necessary.
                    nextSkipDoc = skipper.GetNextSkipDoc();
                }
            }

            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            // of nextDoc():
            long doc;
            while (true)
            {
                doc = docBuffer[docBufferUpto];
                if (doc >= target)
                {
                    break;
                }

                ++docBufferUpto;
            }

            docBufferUpto++;
            return this.doc = (int)(doc);
        }

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene99PostingsReader pclass;
    }

    // Also handles payloads + offsets
    internal sealed class EverythingEnum : PostingsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil(forUtil);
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
        private Lucene99SkipReader skipper;
        private bool skipped;
        private bool prefetchedSkipData;
        internal readonly IndexInput startDocIn;
        internal IndexInput docIn;
        internal readonly IndexInput posIn;
        internal readonly IndexInput payIn;
        internal readonly BytesRef payload;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        // number of docs in this posting list
        private int docFreq;
        // number of positions in this posting list
        private long totalTermFreq;
        // number of docs in or before the current block
        private int blockUpto;
        // doc we last read
        private int doc;
        // accumulator for doc deltas
        private long accum;
        // freq we last read
        private int freq;
        // current position
        private int position;
        // skip these to "catch up":
        private int posPendingCount;
        // before reading positions:
        private long posPendingFP;
        // before reading payloads/offsets:
        private long payPendingFP;
        // Where this term's postings start in the .doc file:
        private long docTermStartFP;
        // Where this term's postings start in the .pos file:
        private long posTermStartFP;
        // file:
        private long payTermStartFP;
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        // no skip data for this term):
        private long skipOffset;
        private int nextSkipDoc;
        // true if we actually need offsets
        private bool needsOffsets;
        // true if we actually need payloads
        private bool needsPayloads;
        // docid when there is a single pulsed posting, otherwise -1
        private int singletonDocID;
        public EverythingEnum(FieldInfo fieldInfo)
        {
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            this.startDocIn = this.docIn;
            this.docIn = null;
            this.posIn = this.posIn.Clone();
            if (indexHasOffsets || indexHasPayloads)
            {
                this.payIn = this.payIn.Clone();
            }
            else
            {
                this.payIn = null;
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

            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
        }

        public bool CanReuse(IndexInput docIn, FieldInfo fieldInfo)
        {
            return docIn == startDocIn && indexHasOffsets == (fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0) && indexHasPayloads == fieldInfo.HasPayloads();
        }

        public EverythingEnum Reset(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState, int flags)
        {
            docFreq = termState.docFreq;
            docTermStartFP = termState.docStartFP;
            posTermStartFP = termState.posStartFP;
            payTermStartFP = termState.payStartFP;
            skipOffset = termState.skipOffset;
            totalTermFreq = termState.totalTermFreq;
            singletonDocID = termState.singletonDocID;
            if (docFreq > 1)
            {
                if (docIn == null)
                {
                    // lazy init
                    docIn = startDocIn.Clone();
                }

                this.pclass.SeekAndPrefetchPostings(docIn, termState);
            }

            posPendingFP = posTermStartFP;
            payPendingFP = payTermStartFP;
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

            this.needsOffsets = PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS);
            this.needsPayloads = PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS);
            doc = -1;
            accum = 0;
            blockUpto = 0;
            if (docFreq > BLOCK_SIZE)
            {
                // we won't skip if target is found in first block
                nextSkipDoc = BLOCK_SIZE - 1;
            }
            else
            {
                // not enough docs for skipping
                nextSkipDoc = NO_MORE_DOCS;
            }

            docBufferUpto = BLOCK_SIZE;
            skipped = false;
            prefetchedSkipData = false;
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
            int left = docFreq - blockUpto;
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docIn, accum, docBuffer);
                pforUtil.Decode(docIn, freqBuffer);
                blockUpto += BLOCK_SIZE;
            }
            else if (docFreq == 1)
            {
                docBuffer[0] = singletonDocID;
                freqBuffer[0] = totalTermFreq;
                docBuffer[1] = NO_MORE_DOCS;
                blockUpto++;
            }
            else
            {
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, true, true);
                PrefixSum(docBuffer, left, accum);
                docBuffer[left] = NO_MORE_DOCS;
                blockUpto += left;
            }

            accum = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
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
                pforUtil.Decode(posIn, posDeltaBuffer);
                if (indexHasPayloads)
                {
                    if (needsPayloads)
                    {
                        pforUtil.Decode(payIn, payloadLengthBuffer);
                        int numBytes = payIn.ReadVInt();
                        if (numBytes > payloadBytes.Length)
                        {
                            payloadBytes = ArrayUtil.GrowNoCopy(payloadBytes, numBytes);
                        }

                        payIn.ReadBytes(payloadBytes, 0, numBytes);
                    }
                    else
                    {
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
                        pforUtil.Decode(payIn, offsetStartDeltaBuffer);
                        pforUtil.Decode(payIn, offsetLengthBuffer);
                    }
                    else
                    {
                        // skip over starts
                        pforUtil.Skip(payIn);
                        // skip over lengths
                        pforUtil.Skip(payIn);
                    }
                }
            }
        }

        public override int NextDoc()
        {
            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            doc = (int)(docBuffer[docBufferUpto]);
            freq = (int)(freqBuffer[docBufferUpto]);
            posPendingCount += freq;
            docBufferUpto++;
            position = 0;
            lastStartOffset = 0;
            return doc;
        }

        public override int Advance(int target)
        {
            if (target > nextSkipDoc)
            {
                if (skipper == null)
                {
                    // Lazy init: first time this enum has ever been used for skipping
                    skipper = new Lucene99SkipReader(docIn.Clone(), MAX_SKIP_LEVELS, true, indexHasOffsets, indexHasPayloads);
                }

                if (!skipped)
                {
                    // since reset() was called; load the skip data:
                    skipper.Init(docTermStartFP + skipOffset, docTermStartFP, posTermStartFP, payTermStartFP, docFreq);
                    skipped = true;
                }

                int newDocUpto = skipper.SkipTo(target) + 1;
                if (newDocUpto > blockUpto - BLOCK_SIZE + docBufferUpto)
                {
                    blockUpto = newDocUpto;
                    // Force to read next block
                    docBufferUpto = BLOCK_SIZE;
                    accum = skipper.GetDoc();
                    docIn.Seek(skipper.GetDocPointer());
                    posPendingFP = skipper.GetPosPointer();
                    payPendingFP = skipper.GetPayPointer();
                    posPendingCount = skipper.GetPosBufferUpto();
                    // new document
                    lastStartOffset = 0;
                    payloadByteUpto = skipper.GetPayloadByteUpto();
                }

                nextSkipDoc = skipper.GetNextSkipDoc();
            }
            else
            {
                // in the background.
                if (prefetchedSkipData == false)
                {
                    this.pclass.PrefetchSkipData(docIn, docTermStartFP, skipOffset);
                    prefetchedSkipData = true;
                }
            }

            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            // Now scan:
            long doc;
            while (true)
            {
                doc = docBuffer[docBufferUpto];
                freq = (int)(freqBuffer[docBufferUpto]);
                posPendingCount += freq;
                docBufferUpto++;
                if (doc >= target)
                {
                    break;
                }
            }

            position = 0;
            lastStartOffset = 0;
            return this.doc = (int)(doc);
        }

        // blocks only to sum up how many positions to skip
        private void SkipPositions()
        {
            // Skip positions now:
            int toSkip = posPendingCount - freq;
            int leftInBlock = BLOCK_SIZE - posBufferUpto;
            if (toSkip < leftInBlock)
            {
                int end = posBufferUpto + toSkip;
                while (posBufferUpto < end)
                {
                    if (indexHasPayloads)
                    {
                        payloadByteUpto += payloadLengthBuffer[posBufferUpto];
                    }

                    posBufferUpto++;
                }
            }
            else
            {
                toSkip -= leftInBlock;
                while (toSkip >= BLOCK_SIZE)
                {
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
                while (posBufferUpto < toSkip)
                {
                    if (indexHasPayloads)
                    {
                        payloadByteUpto += payloadLengthBuffer[posBufferUpto];
                    }

                    posBufferUpto++;
                }
            }

            position = 0;
            lastStartOffset = 0;
        }

        public override int NextPosition()
        {
            if (posPendingFP != -1)
            {
                posIn.Seek(posPendingFP);
                posPendingFP = -1;
                if (payPendingFP != -1 && payIn != null)
                {
                    payIn.Seek(payPendingFP);
                    payPendingFP = -1;
                }

                // Force buffer refill:
                posBufferUpto = BLOCK_SIZE;
            }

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

        private readonly Lucene99PostingsReader pclass;
    }

    internal sealed class BlockImpactsDocsEnum : ImpactsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil(forUtil);
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE + 1];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        private readonly Lucene99ScoreSkipReader skipper;
        internal readonly IndexInput docIn;
        internal readonly bool indexHasFreqs;
        // number of docs in this posting list
        private int docFreq;
        // number of documents in or before the current block
        private int blockUpto;
        // doc we last read
        private int doc;
        // accumulator for doc deltas
        private long accum;
        private int nextSkipDoc = -1;
        // (needsFreq=false)
        private bool isFreqsRead;
        public BlockImpactsDocsEnum(FieldInfo fieldInfo, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState)
        {
            indexHasFreqs = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            bool indexHasPositions = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            bool indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            bool indexHasPayloads = fieldInfo.HasPayloads();
            this.docIn = this.docIn.Clone();
            docFreq = termState.docFreq;
            this.pclass.SeekAndPrefetchPostings(docIn, termState);
            this.pclass. // Impacts almost certainly need skip data
            PrefetchSkipData(docIn, termState.docStartFP, termState.skipOffset);
            doc = -1;
            accum = 0;
            blockUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            skipper = new Lucene99ScoreSkipReader(docIn.Clone(), MAX_SKIP_LEVELS, indexHasPositions, indexHasOffsets, indexHasPayloads);
            skipper.Init(termState.docStartFP + termState.skipOffset, termState.docStartFP, termState.posStartFP, termState.payStartFP, docFreq);
            // advance()
            docBuffer[BLOCK_SIZE] = NO_MORE_DOCS;
            this.isFreqsRead = true;
            if (indexHasFreqs == false)
            {
                DummyArrays.Fill(freqBuffer, 1);
            }
        }

        public override int Freq()
        {
            if (isFreqsRead == false)
            {
                // read freqBuffer for this block
                pforUtil.Decode(docIn, freqBuffer);
                isFreqsRead = true;
            }

            return (int)(freqBuffer[docBufferUpto - 1]);
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillDocs()
        {
            // after it
            if (isFreqsRead == false)
            {
                pforUtil.Skip(docIn);
                isFreqsRead = true;
            }

            int left = docFreq - blockUpto;
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docIn, accum, docBuffer);
                if (indexHasFreqs)
                {
                    isFreqsRead = false;
                }

                blockUpto += BLOCK_SIZE;
            }
            else
            {
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreqs, true);
                PrefixSum(docBuffer, left, accum);
                docBuffer[left] = NO_MORE_DOCS;
                blockUpto += left;
            }

            accum = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
        }

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                // is a little different from MultiLevelSkipListReader
                int newDocUpto = skipper.SkipTo(target) + 1;
                if (newDocUpto >= blockUpto)
                {
                    blockUpto = newDocUpto;
                    // Force to read next block
                    docBufferUpto = BLOCK_SIZE;
                    accum = skipper.GetDoc();
                    docIn.Seek(skipper.GetDocPointer());
                    isFreqsRead = true;
                }

                // foresee whether skipper is necessary.
                nextSkipDoc = skipper.GetNextSkipDoc();
            }
        }

        public override Impacts GetImpacts()
        {
            // not returning impacts over a bigger range of doc IDs than necessary.
            AdvanceShallow(doc);
            return skipper.GetImpacts();
        }

        public override int NextDoc()
        {
            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            return this.doc = (int)(docBuffer[docBufferUpto++]);
        }

        public override int Advance(int target)
        {
            if (target > nextSkipDoc)
            {
                AdvanceShallow(target);
            }

            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            this.doc = (int)(docBuffer[next]);
            docBufferUpto = next + 1;
            return doc;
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

        public override long Cost()
        {
            return docFreq;
        }

        private readonly Lucene99PostingsReader pclass;
    }

    internal sealed class BlockImpactsPostingsEnum : ImpactsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil(forUtil);
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private readonly long[] posDeltaBuffer = new long[BLOCK_SIZE];
        private int docBufferUpto;
        private int posBufferUpto;
        private readonly Lucene99ScoreSkipReader skipper;
        internal readonly IndexInput docIn;
        internal readonly IndexInput posIn;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        // number of docs in this posting list
        private int docFreq;
        // number of positions in this posting list
        private long totalTermFreq;
        // how many docs we've read
        private int docUpto;
        // doc we last read
        private int doc;
        // accumulator for doc deltas
        private long accum;
        // freq we last read
        private int freq;
        // current position
        private int position;
        // skip these to "catch up":
        private int posPendingCount;
        // before reading positions:
        private long posPendingFP;
        // Where this term's postings start in the .doc file:
        private long docTermStartFP;
        // Where this term's postings start in the .pos file:
        private long posTermStartFP;
        // file:
        private long payTermStartFP;
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        private int nextSkipDoc = -1;
        public BlockImpactsPostingsEnum(FieldInfo fieldInfo, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState)
        {
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            this.docIn = this.docIn.Clone();
            this.posIn = this.posIn.Clone();
            docFreq = termState.docFreq;
            docTermStartFP = termState.docStartFP;
            posTermStartFP = termState.posStartFP;
            payTermStartFP = termState.payStartFP;
            totalTermFreq = termState.totalTermFreq;
            this.pclass.SeekAndPrefetchPostings(docIn, termState);
            this.pclass.PrefetchSkipData(docIn, termState.docStartFP, termState.skipOffset);
            posPendingFP = posTermStartFP;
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
            accum = 0;
            docUpto = 0;
            docBufferUpto = BLOCK_SIZE;
            skipper = new Lucene99ScoreSkipReader(docIn.Clone(), MAX_SKIP_LEVELS, true, indexHasOffsets, indexHasPayloads);
            skipper.Init(docTermStartFP + termState.skipOffset, docTermStartFP, posTermStartFP, payTermStartFP, docFreq);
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
            int left = docFreq - docUpto;
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docIn, accum, docBuffer);
                pforUtil.Decode(docIn, freqBuffer);
            }
            else
            {
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, true, true);
                PrefixSum(docBuffer, left, accum);
                docBuffer[left] = NO_MORE_DOCS;
            }

            accum = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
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
                            posIn.Seek(posIn.GetFilePointer() + payloadLength);
                        }
                    }
                    else
                    {
                        posDeltaBuffer[i] = code;
                    }

                    if (indexHasOffsets)
                    {
                        if ((posIn.ReadVInt() & 1) != 0)
                        {
                            // offset length changed
                            posIn.ReadVInt();
                        }
                    }
                }
            }
            else
            {
                pforUtil.Decode(posIn, posDeltaBuffer);
            }
        }

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                // is a little different from MultiLevelSkipListReader
                int newDocUpto = skipper.SkipTo(target) + 1;
                if (newDocUpto > docUpto)
                {
                    docUpto = newDocUpto;
                    // Force to read next block
                    docBufferUpto = BLOCK_SIZE;
                    accum = skipper.GetDoc();
                    posPendingFP = skipper.GetPosPointer();
                    posPendingCount = skipper.GetPosBufferUpto();
                    docIn.Seek(skipper.GetDocPointer());
                }

                // foresee whether skipper is necessary.
                nextSkipDoc = skipper.GetNextSkipDoc();
            }
        }

        public override Impacts GetImpacts()
        {
            AdvanceShallow(doc);
            return skipper.GetImpacts();
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target > nextSkipDoc)
            {
                AdvanceShallow(target);
            }

            if (docBufferUpto == BLOCK_SIZE)
            {
                RefillDocs();
            }

            int next = FindFirstGreater(docBuffer, target, docBufferUpto);
            if (next == BLOCK_SIZE)
            {
                return doc = NO_MORE_DOCS;
            }

            this.doc = (int)(docBuffer[next]);
            this.freq = (int)(freqBuffer[next]);
            for (int i = docBufferUpto; i <= next; ++i)
            {
                posPendingCount += freqBuffer[i];
            }

            docUpto += next - docBufferUpto + 1;
            docBufferUpto = next + 1;
            position = 0;
            return doc;
        }

        // blocks only to sum up how many positions to skip
        private void SkipPositions()
        {
            // Skip positions now:
            int toSkip = posPendingCount - freq;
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
                    pforUtil.Skip(posIn);
                    toSkip -= BLOCK_SIZE;
                }

                RefillPositions();
                posBufferUpto = toSkip;
            }

            position = 0;
        }

        public override int NextPosition()
        {
            if (posPendingFP != -1)
            {
                posIn.Seek(posPendingFP);
                posPendingFP = -1;
                // Force buffer refill:
                posBufferUpto = BLOCK_SIZE;
            }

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

            position += posDeltaBuffer[posBufferUpto++];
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

        private readonly Lucene99PostingsReader pclass;
    }

    internal sealed class BlockImpactsEverythingEnum : ImpactsEnum
    {
        internal readonly ForUtil forUtil = new ForUtil();
        internal readonly ForDeltaUtil forDeltaUtil = new ForDeltaUtil(forUtil);
        internal readonly PForUtil pforUtil = new PForUtil(forUtil);
        private readonly long[] docBuffer = new long[BLOCK_SIZE];
        private readonly long[] freqBuffer = new long[BLOCK_SIZE];
        private readonly long[] posDeltaBuffer = new long[BLOCK_SIZE];
        private readonly long[] payloadLengthBuffer;
        private readonly long[] offsetStartDeltaBuffer;
        private readonly long[] offsetLengthBuffer;
        private byte[] payloadBytes;
        private int payloadByteUpto;
        private int payloadLength;
        private int lastStartOffset;
        private int startOffset = -1;
        private int endOffset = -1;
        private int docBufferUpto;
        private int posBufferUpto;
        private readonly Lucene99ScoreSkipReader skipper;
        internal readonly IndexInput docIn;
        internal readonly IndexInput posIn;
        internal readonly IndexInput payIn;
        internal readonly BytesRef payload;
        internal readonly bool indexHasFreq;
        internal readonly bool indexHasPos;
        internal readonly bool indexHasOffsets;
        internal readonly bool indexHasPayloads;
        // number of docs in this posting list
        private int docFreq;
        // number of positions in this posting list
        private long totalTermFreq;
        // how many docs we've read
        private int docUpto;
        // for how many docs we've read positions, offsets, and payloads
        private int posDocUpTo;
        // doc we last read
        private int doc;
        // accumulator for doc deltas
        private long accum;
        // current position
        private int position;
        // skip these to "catch up":
        private int posPendingCount;
        // before reading positions:
        private long posPendingFP;
        // before reading payloads/offsets:
        private long payPendingFP;
        // Where this term's postings start in the .doc file:
        private long docTermStartFP;
        // Where this term's postings start in the .pos file:
        private long posTermStartFP;
        // file:
        private long payTermStartFP;
        // decode vs vInt decode the block:
        private long lastPosBlockFP;
        private int nextSkipDoc = -1;
        private readonly bool needsPositions;
        // true if we actually need offsets
        private readonly bool needsOffsets;
        // true if we actually need payloads
        private readonly bool needsPayloads;
        private bool isFreqsRead;
        private long seekTo = -1;
        public BlockImpactsEverythingEnum(FieldInfo fieldInfo, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState, int flags)
        {
            indexHasFreq = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0;
            indexHasPos = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
            indexHasOffsets = fieldInfo.GetIndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
            indexHasPayloads = fieldInfo.HasPayloads();
            needsPositions = PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS);
            needsOffsets = PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS);
            needsPayloads = PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS);
            this.docIn = this.docIn.Clone();
            if (indexHasPos && needsPositions)
            {
                this.posIn = this.posIn.Clone();
            }
            else
            {
                this.posIn = null;
            }

            if ((indexHasOffsets && needsOffsets) || (indexHasPayloads && needsPayloads))
            {
                this.payIn = this.payIn.Clone();
            }
            else
            {
                this.payIn = null;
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

            docFreq = termState.docFreq;
            docTermStartFP = termState.docStartFP;
            posTermStartFP = termState.posStartFP;
            payTermStartFP = termState.payStartFP;
            totalTermFreq = termState.totalTermFreq;
            this.pclass.SeekAndPrefetchPostings(docIn, termState);
            this.pclass.PrefetchSkipData(docIn, termState.docStartFP, termState.skipOffset);
            posPendingFP = posTermStartFP;
            payPendingFP = payTermStartFP;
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
            accum = 0;
            docUpto = 0;
            posDocUpTo = 0;
            isFreqsRead = true;
            docBufferUpto = BLOCK_SIZE;
            skipper = new Lucene99ScoreSkipReader(docIn.Clone(), MAX_SKIP_LEVELS, indexHasPos, indexHasOffsets, indexHasPayloads);
            skipper.Init(docTermStartFP + termState.skipOffset, docTermStartFP, posTermStartFP, payTermStartFP, docFreq);
            if (indexHasFreq == false)
            {
                for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
                {
                    freqBuffer[i] = 1;
                }
            }
        }

        public override int Freq()
        {
            if (indexHasFreq && (isFreqsRead == false))
            {
                // read freqBuffer for this block
                pforUtil.Decode(docIn, freqBuffer);
                isFreqsRead = true;
            }

            return (int)(freqBuffer[docBufferUpto - 1]);
        }

        public override int DocID()
        {
            return doc;
        }

        private void RefillDocs()
        {
            if (indexHasFreq)
            {
                if (isFreqsRead == false)
                {
                    // skip it
                    if (indexHasPos && needsPositions && (posDocUpTo < docUpto))
                    {
                        // load the previous freq block
                        pforUtil.Decode(docIn, freqBuffer);
                    }
                    else
                    {
                        // skip it
                        pforUtil.Skip(docIn);
                    }

                    isFreqsRead = true;
                }

                if (indexHasPos && needsPositions)
                {
                    while (posDocUpTo < docUpto)
                    {
                        // catch on positions, bring posPendingCount upto the current doc
                        posPendingCount += freqBuffer[docBufferUpto - (docUpto - posDocUpTo)];
                        posDocUpTo++;
                    }
                }
            }

            int left = docFreq - docUpto;
            if (left >= BLOCK_SIZE)
            {
                forDeltaUtil.DecodeAndPrefixSum(docIn, accum, docBuffer);
                if (indexHasFreq)
                {
                    isFreqsRead = false;
                }
            }
            else
            {
                PostingsUtil.ReadVIntBlock(docIn, docBuffer, freqBuffer, left, indexHasFreq, true);
                PrefixSum(docBuffer, left, accum);
                docBuffer[left] = NO_MORE_DOCS;
            }

            accum = docBuffer[BLOCK_SIZE - 1];
            docBufferUpto = 0;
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
                pforUtil.Decode(posIn, posDeltaBuffer);
                if (indexHasPayloads && payIn != null)
                {
                    if (needsPayloads)
                    {
                        pforUtil.Decode(payIn, payloadLengthBuffer);
                        int numBytes = payIn.ReadVInt();
                        if (numBytes > payloadBytes.Length)
                        {
                            payloadBytes = ArrayUtil.GrowNoCopy(payloadBytes, numBytes);
                        }

                        payIn.ReadBytes(payloadBytes, 0, numBytes);
                    }
                    else
                    {
                        // skip over lengths
                        pforUtil.Skip(payIn);
                        // read length of payloadBytes
                        int numBytes = payIn.ReadVInt();
                        // skip over payloadBytes
                        payIn.Seek(payIn.GetFilePointer() + numBytes);
                    }

                    payloadByteUpto = 0;
                }

                if (indexHasOffsets && payIn != null)
                {
                    if (needsOffsets)
                    {
                        pforUtil.Decode(payIn, offsetStartDeltaBuffer);
                        pforUtil.Decode(payIn, offsetLengthBuffer);
                    }
                    else
                    {
                        // skip over starts
                        pforUtil.Skip(payIn);
                        // skip over lengths
                        pforUtil.Skip(payIn);
                    }
                }
            }
        }

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                // is a little different from MultiLevelSkipListReader
                int newDocUpto = skipper.SkipTo(target) + 1;
                if (newDocUpto > docUpto)
                {
                    docUpto = newDocUpto;
                    posDocUpTo = docUpto;
                    // Force to read next block
                    docBufferUpto = BLOCK_SIZE;
                    accum = skipper.GetDoc();
                    posPendingFP = skipper.GetPosPointer();
                    payPendingFP = skipper.GetPayPointer();
                    posPendingCount = skipper.GetPosBufferUpto();
                    // new document
                    lastStartOffset = 0;
                    // actually, this is just lastSkipEntry
                    payloadByteUpto = skipper.GetPayloadByteUpto();
                    // delay the seek
                    seekTo = skipper.GetDocPointer();
                }

                // foresee whether skipper is necessary.
                nextSkipDoc = skipper.GetNextSkipDoc();
            }
        }

        public override Impacts GetImpacts()
        {
            AdvanceShallow(doc);
            return skipper.GetImpacts();
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target > nextSkipDoc)
            {
                AdvanceShallow(target);
            }

            if (docBufferUpto == BLOCK_SIZE)
            {
                if (seekTo >= 0)
                {
                    docIn.Seek(seekTo);
                    seekTo = -1;
                    // reset isFreqsRead
                    isFreqsRead = true;
                }

                RefillDocs();
            }

            // Now scan:
            long doc;
            while (true)
            {
                doc = docBuffer[docBufferUpto];
                docBufferUpto++;
                docUpto++;
                if (doc >= target)
                {
                    break;
                }

                if (docBufferUpto == BLOCK_SIZE)
                {
                    return this.doc = NO_MORE_DOCS;
                }
            }

            position = 0;
            lastStartOffset = 0;
            return this.doc = (int)(doc);
        }

        // blocks only to sum up how many positions to skip
        private void SkipPositions()
        {
            // Skip positions now:
            int toSkip = posPendingCount - (int)(freqBuffer[docBufferUpto - 1]);
            int leftInBlock = BLOCK_SIZE - posBufferUpto;
            if (toSkip < leftInBlock)
            {
                int end = posBufferUpto + toSkip;
                while (posBufferUpto < end)
                {
                    if (indexHasPayloads)
                    {
                        payloadByteUpto += payloadLengthBuffer[posBufferUpto];
                    }

                    posBufferUpto++;
                }
            }
            else
            {
                toSkip -= leftInBlock;
                while (toSkip >= BLOCK_SIZE)
                {
                    pforUtil.Skip(posIn);
                    if (indexHasPayloads && payIn != null)
                    {
                        // Skip payloadLength block:
                        pforUtil.Skip(payIn);
                        // Skip payloadBytes block:
                        int numBytes = payIn.ReadVInt();
                        payIn.Seek(payIn.GetFilePointer() + numBytes);
                    }

                    if (indexHasOffsets && payIn != null)
                    {
                        pforUtil.Skip(payIn);
                        pforUtil.Skip(payIn);
                    }

                    toSkip -= BLOCK_SIZE;
                }

                RefillPositions();
                payloadByteUpto = 0;
                posBufferUpto = 0;
                while (posBufferUpto < toSkip)
                {
                    if (indexHasPayloads)
                    {
                        payloadByteUpto += payloadLengthBuffer[posBufferUpto];
                    }

                    posBufferUpto++;
                }
            }

            position = 0;
            lastStartOffset = 0;
        }

        public override int NextPosition()
        {
            if (indexHasPos == false || needsPositions == false)
            {
                return -1;
            }

            if (isFreqsRead == false)
            {
                // read freqBuffer for this docs block
                pforUtil.Decode(docIn, freqBuffer);
                isFreqsRead = true;
            }

            while (posDocUpTo < docUpto)
            {
                // bring posPendingCount upto the current doc
                posPendingCount += freqBuffer[docBufferUpto - (docUpto - posDocUpTo)];
                posDocUpTo++;
            }

            if (posPendingFP != -1)
            {
                posIn.Seek(posPendingFP);
                posPendingFP = -1;
                if (payPendingFP != -1 && payIn != null)
                {
                    payIn.Seek(payPendingFP);
                    payPendingFP = -1;
                }

                // Force buffer refill:
                posBufferUpto = BLOCK_SIZE;
            }

            if (posPendingCount > freqBuffer[docBufferUpto - 1])
            {
                SkipPositions();
                posPendingCount = (int)(freqBuffer[docBufferUpto - 1]);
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

            if (indexHasOffsets && needsOffsets)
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

        private readonly Lucene99PostingsReader pclass;
    }

    private void SeekAndPrefetchPostings(IndexInput docIn, Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state)
    {
        if (docIn.GetFilePointer() != state.docStartFP)
        {
            // docs is a good start already.
            docIn.Seek(state.docStartFP);
            if (state.skipOffset < 0)
            {
                // holds the first byte of the postings list.
                docIn.Prefetch(state.docStartFP, 1);
            }
            else if (state.skipOffset <= MAX_POSTINGS_SIZE_FOR_FULL_PREFETCH)
            {
                // make sure to include some skip data.
                docIn.Prefetch(state.docStartFP, state.skipOffset + 1);
            }
            else
            {
                // skip data when we have evidence that it is used.
                docIn.Prefetch(state.docStartFP, 1);
            }
        }
    }

    private void PrefetchSkipData(IndexInput docIn, long docStartFP, long skipOffset)
    {
        if (skipOffset > MAX_POSTINGS_SIZE_FOR_FULL_PREFETCH)
        {
            // #seekAndPrefetchPostings
            docIn.Prefetch(docStartFP + skipOffset, 1);
        }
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