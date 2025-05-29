using static Org.Apache.Lucene.Codecs.Lucene912.Lucene912PostingsFormat;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene912;
public class Lucene912PostingsWriter : PushPostingsWriterBase
{
    internal static readonly Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState EMPTY_STATE = new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
    internal Org.Apache.Lucene.Store.IndexOutput metaOut;
    internal Org.Apache.Lucene.Store.IndexOutput docOut;
    internal Org.Apache.Lucene.Store.IndexOutput posOut;
    internal Org.Apache.Lucene.Store.IndexOutput payOut;
    internal Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState lastState;
    // Holds starting file pointers for current term:
    private long docStartFP;
    private long posStartFP;
    private long payStartFP;
    internal readonly long[] docDeltaBuffer;
    internal readonly long[] freqBuffer;
    private int docBufferUpto;
    internal readonly long[] posDeltaBuffer;
    internal readonly long[] payloadLengthBuffer;
    internal readonly long[] offsetStartDeltaBuffer;
    internal readonly long[] offsetLengthBuffer;
    private int posBufferUpto;
    private byte[] payloadBytes;
    private int payloadByteUpto;
    private int level0LastDocID;
    private long level0LastPosFP;
    private long level0LastPayFP;
    private int level1LastDocID;
    private long level1LastPosFP;
    private long level1LastPayFP;
    private int docID;
    private int lastDocID;
    private int lastPosition;
    private int lastStartOffset;
    private int docCount;
    private readonly PForUtil pforUtil;
    private readonly ForDeltaUtil forDeltaUtil;
    private bool fieldHasNorms;
    private NumericDocValues norms;
    private readonly CompetitiveImpactAccumulator level0FreqNormAccumulator = new CompetitiveImpactAccumulator();
    private readonly CompetitiveImpactAccumulator level1CompetitiveFreqNormAccumulator = new CompetitiveImpactAccumulator();
    private int maxNumImpactsAtLevel0;
    private int maxImpactNumBytesAtLevel0;
    private int maxNumImpactsAtLevel1;
    private int maxImpactNumBytesAtLevel1;
    /// <summary>
    /// Scratch output that we use to be able to prepend the encoded length, e.g. impacts.
    /// </summary>
    private readonly ByteBuffersDataOutput scratchOutput = ByteBuffersDataOutput.NewResettableInstance();
    /// <summary>
    /// Output for a single block. This is useful to be able to prepend skip data before each block,
    /// which can only be computed once the block is encoded. The content is then typically copied to
    /// {@link #level1Output}.
    /// </summary>
    private readonly ByteBuffersDataOutput level0Output = ByteBuffersDataOutput.NewResettableInstance();
    /// <summary>
    /// Output for groups of 32 blocks. This is useful to prepend skip data for these 32 blocks, which
    /// can only be done once we have encoded these 32 blocks. The content is then typically copied to
    /// {@link #docCount}.
    /// </summary>
    private readonly ByteBuffersDataOutput level1Output = ByteBuffersDataOutput.NewResettableInstance();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene912PostingsWriter(SegmentWriteState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.META_EXTENSION);
        string docFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.DOC_EXTENSION);
        metaOut = state.directory.CreateOutput(metaFileName, state.context);
        Org.Apache.Lucene.Store.IndexOutput posOut = null;
        Org.Apache.Lucene.Store.IndexOutput payOut = null;
        bool success = false;
        try
        {
            docOut = state.directory.CreateOutput(docFileName, state.context);
            CodecUtil.WriteIndexHeader(metaOut, META_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(docOut, DOC_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            ForUtil forUtil = new ForUtil();
            forDeltaUtil = new ForDeltaUtil();
            pforUtil = new PForUtil(forUtil);
            if (state.fieldInfos.HasProx())
            {
                posDeltaBuffer = new long[BLOCK_SIZE];
                string posFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.POS_EXTENSION);
                posOut = state.directory.CreateOutput(posFileName, state.context);
                CodecUtil.WriteIndexHeader(posOut, POS_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                if (state.fieldInfos.HasPayloads())
                {
                    payloadBytes = new byte[128];
                    payloadLengthBuffer = new long[BLOCK_SIZE];
                }
                else
                {
                    payloadBytes = null;
                    payloadLengthBuffer = null;
                }

                if (state.fieldInfos.HasOffsets())
                {
                    offsetStartDeltaBuffer = new long[BLOCK_SIZE];
                    offsetLengthBuffer = new long[BLOCK_SIZE];
                }
                else
                {
                    offsetStartDeltaBuffer = null;
                    offsetLengthBuffer = null;
                }

                if (state.fieldInfos.HasPayloads() || state.fieldInfos.HasOffsets())
                {
                    string payFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene912PostingsFormat.PAY_EXTENSION);
                    payOut = state.directory.CreateOutput(payFileName, state.context);
                    CodecUtil.WriteIndexHeader(payOut, PAY_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                }
            }
            else
            {
                posDeltaBuffer = null;
                payloadLengthBuffer = null;
                offsetStartDeltaBuffer = null;
                offsetLengthBuffer = null;
                payloadBytes = null;
            }

            this.payOut = payOut;
            this.posOut = posOut;
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(metaOut, docOut, posOut, payOut);
            }
        }

        docDeltaBuffer = new long[BLOCK_SIZE];
        freqBuffer = new long[BLOCK_SIZE];
    }

    public override Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState NewTermState()
    {
        return new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
    }

    public override void Init(Org.Apache.Lucene.Store.IndexOutput termsOut, SegmentWriteState state)
    {
        CodecUtil.WriteIndexHeader(termsOut, TERMS_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        termsOut.WriteVInt(BLOCK_SIZE);
    }

    public override void SetField(FieldInfo fieldInfo)
    {
        base.SetField(fieldInfo);
        lastState = EMPTY_STATE;
        fieldHasNorms = fieldInfo.HasNorms();
    }

    public override void StartTerm(NumericDocValues norms)
    {
        docStartFP = docOut.GetFilePointer();
        if (writePositions)
        {
            posStartFP = posOut.GetFilePointer();
            level1LastPosFP = level0LastPosFP = posStartFP;
            if (writePayloads || writeOffsets)
            {
                payStartFP = payOut.GetFilePointer();
                level1LastPayFP = level0LastPayFP = payStartFP;
            }
        }

        lastDocID = -1;
        level0LastDocID = -1;
        level1LastDocID = -1;
        this.norms = norms;
        if (writeFreqs)
        {
            level0FreqNormAccumulator.Clear();
        }
    }

    public override void StartDoc(int docID, int termDocFreq)
    {
        if (docBufferUpto == BLOCK_SIZE)
        {
            FlushDocBlock(false);
            docBufferUpto = 0;
        }

        int docDelta = docID - lastDocID;
        if (docID < 0 || docDelta <= 0)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("docs out of order (" + docID + " <= " + lastDocID + " )", docOut);
        }

        docDeltaBuffer[docBufferUpto] = docDelta;
        if (writeFreqs)
        {
            freqBuffer[docBufferUpto] = termDocFreq;
        }

        this.docID = docID;
        lastPosition = 0;
        lastStartOffset = 0;
        if (writeFreqs)
        {
            long norm;
            if (fieldHasNorms)
            {
                bool found = norms.AdvanceExact(docID);
                if (found == false)
                {
                    // This can happen if indexing hits a problem after adding a doc to the
                    // postings but before buffering the norm. Such documents are written
                    // deleted and will go away on the first merge.
                    norm = 1L;
                }
                else
                {
                    norm = norms.LongValue();
                    if (!(norm != 0))
                        Debug.Fail(docID);
                }
            }
            else
            {
                norm = 1L;
            }

            level0FreqNormAccumulator.Add(termDocFreq, norm);
        }
    }

    public override void AddPosition(int position, BytesRef payload, int startOffset, int endOffset)
    {
        if (position > IndexWriter.MAX_POSITION)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("position=" + position + " is too large (> IndexWriter.MAX_POSITION=" + IndexWriter.MAX_POSITION + ")", docOut);
        }

        if (position < 0)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("position=" + position + " is < 0", docOut);
        }

        posDeltaBuffer[posBufferUpto] = position - lastPosition;
        if (writePayloads)
        {
            if (payload == null || payload.length == 0)
            {
                // no payload
                payloadLengthBuffer[posBufferUpto] = 0;
            }
            else
            {
                payloadLengthBuffer[posBufferUpto] = payload.length;
                if (payloadByteUpto + payload.length > payloadBytes.Length)
                {
                    payloadBytes = ArrayUtil.Grow(payloadBytes, payloadByteUpto + payload.length);
                }

                Array.Copy(payload.bytes, payload.offset, payloadBytes, payloadByteUpto, payload.length);
                payloadByteUpto += payload.length;
            }
        }

        if (writeOffsets)
        {
            if (!(startOffset >= lastStartOffset))
                Debug.Fail("startOffset>=lastStartOffset");
            if (!(endOffset >= startOffset))
                Debug.Fail("endOffset>=startOffset");
            offsetStartDeltaBuffer[posBufferUpto] = startOffset - lastStartOffset;
            offsetLengthBuffer[posBufferUpto] = endOffset - startOffset;
            lastStartOffset = startOffset;
        }

        posBufferUpto++;
        lastPosition = position;
        if (posBufferUpto == BLOCK_SIZE)
        {
            pforUtil.Encode(posDeltaBuffer, posOut);
            if (writePayloads)
            {
                pforUtil.Encode(payloadLengthBuffer, payOut);
                payOut.WriteVInt(payloadByteUpto);
                payOut.WriteBytes(payloadBytes, 0, payloadByteUpto);
                payloadByteUpto = 0;
            }

            if (writeOffsets)
            {
                pforUtil.Encode(offsetStartDeltaBuffer, payOut);
                pforUtil.Encode(offsetLengthBuffer, payOut);
            }

            posBufferUpto = 0;
        }
    }

    public override void FinishDoc()
    {
        docBufferUpto++;
        docCount++;
        lastDocID = docID;
    }

    /// <summary>
    /// Special vints that are encoded on 2 bytes if they require 15 bits or less. VInt becomes
    /// especially slow when the number of bytes is variable, so this special layout helps in the case
    /// when the number likely requires 15 bits or less
    /// </summary>
    internal static void WriteVInt15(Org.Apache.Lucene.Store.DataOutput @out, int v)
    {
        if (!(v >= 0))
            Debug.Fail("v>=0");
        WriteVLong15(@out, v);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#writeVInt15(DataOutput, int)</remarks>
    internal static void WriteVLong15(Org.Apache.Lucene.Store.DataOutput @out, long v)
    {
        if (!(v >= 0))
            Debug.Fail("v>=0");
        if ((v & ~0x7FFFL) == 0)
        {
            @out.WriteShort((short)(v));
        }
        else
        {
            @out.WriteShort((short)((0x8000 | (v & 0x7FFF))));
            @out.WriteVLong(v >> 15);
        }
    }

    private void FlushDocBlock(bool finishTerm)
    {
        if (!(docBufferUpto != 0))
            Debug.Fail("docBufferUpto!=0");
        if (docBufferUpto < BLOCK_SIZE)
        {
            if (!(finishTerm))
                Debug.Fail("finishTerm");
            PostingsUtil.WriteVIntBlock(level0Output, docDeltaBuffer, freqBuffer, docBufferUpto, writeFreqs);
        }
        else
        {
            if (writeFreqs)
            {
                IList<Org.Apache.Lucene.Index.Impact> impacts = level0FreqNormAccumulator.GetCompetitiveFreqNormPairs();
                if (impacts.Count > maxNumImpactsAtLevel0)
                {
                    maxNumImpactsAtLevel0 = impacts.Count;
                }

                WriteImpacts(impacts, scratchOutput);
                if (!(level0Output.Count() == 0))
                    Debug.Fail("level0Output.Count==0");
                if (scratchOutput.Count() > maxImpactNumBytesAtLevel0)
                {
                    maxImpactNumBytesAtLevel0 = Math.ToIntExact(scratchOutput.Count);
                }

                level0Output.WriteVLong(scratchOutput.Count);
                scratchOutput.CopyTo(level0Output);
                scratchOutput.Reset();
                if (writePositions)
                {
                    level0Output.WriteVLong(posOut.GetFilePointer() - level0LastPosFP);
                    level0Output.WriteByte((byte)(posBufferUpto));
                    level0LastPosFP = posOut.GetFilePointer();
                    if (writeOffsets || writePayloads)
                    {
                        level0Output.WriteVLong(payOut.GetFilePointer() - level0LastPayFP);
                        level0Output.WriteVInt(payloadByteUpto);
                        level0LastPayFP = payOut.GetFilePointer();
                    }
                }
            }

            long numSkipBytes = level0Output.Count();
            forDeltaUtil.EncodeDeltas(docDeltaBuffer, level0Output);
            if (writeFreqs)
            {
                pforUtil.Encode(freqBuffer, level0Output);
            }

            // docID - lastBlockDocID is at least 128, so it can never fit a single byte with a vint
            // Even if we subtracted 128, only extremely dense blocks would be eligible to a single byte
            // so let's go with 2 bytes right away
            WriteVInt15(scratchOutput, docID - level0LastDocID);
            WriteVLong15(scratchOutput, level0Output.Count);
            numSkipBytes += scratchOutput.Count();
            level1Output.WriteVLong(numSkipBytes);
            scratchOutput.CopyTo(level1Output);
            scratchOutput.Reset();
        }

        level0Output.CopyTo(level1Output);
        level0Output.Reset();
        level0LastDocID = docID;
        if (writeFreqs)
        {
            level1CompetitiveFreqNormAccumulator.AddAll(level0FreqNormAccumulator);
            level0FreqNormAccumulator.Clear();
        }

        if ((docCount & LEVEL1_MASK) == 0)
        {
            // true every 32 blocks (4,096 docs)
            WriteLevel1SkipData();
            level1LastDocID = docID;
            level1CompetitiveFreqNormAccumulator.Clear();
        }
        else if (finishTerm)
        {
            level1Output.CopyTo(docOut);
            level1Output.Reset();
            level1CompetitiveFreqNormAccumulator.Clear();
        }
    }

    private void WriteLevel1SkipData()
    {
        docOut.WriteVInt(docID - level1LastDocID);
        long numImpactBytes = scratchOutput.Count();
        long level1End;
        if (writeFreqs)
        {
            IList<Org.Apache.Lucene.Index.Impact> impacts = level1CompetitiveFreqNormAccumulator.GetCompetitiveFreqNormPairs();
            if (impacts.Count > maxNumImpactsAtLevel1)
            {
                maxNumImpactsAtLevel1 = impacts.Count;
            }

            WriteImpacts(impacts, scratchOutput);
            numImpactBytes = scratchOutput.Count();
            if (numImpactBytes > maxImpactNumBytesAtLevel1)
            {
                maxImpactNumBytesAtLevel1 = Math.ToIntExact(numImpactBytes);
            }

            if (writePositions)
            {
                scratchOutput.WriteVLong(posOut.GetFilePointer() - level1LastPosFP);
                scratchOutput.WriteByte((byte)(posBufferUpto));
                level1LastPosFP = posOut.GetFilePointer();
                if (writeOffsets || writePayloads)
                {
                    scratchOutput.WriteVLong(payOut.GetFilePointer() - level1LastPayFP);
                    scratchOutput.WriteVInt(payloadByteUpto);
                    level1LastPayFP = payOut.GetFilePointer();
                }
            }

            long level1Len = 2 * sizeof(short) + scratchOutput.Count() + level1Output.Count();
            docOut.WriteVLong(level1Len);
            level1End = docOut.GetFilePointer() + level1Len;
            // There are at most 128 impacts, that require at most 2 bytes each
            if (!(numImpactBytes <= short.MaxValue))
                Debug.Fail("numImpactBytes<=short.MaxValue");
            // Like impacts plus a few vlongs, still way under the max short value
            if (!(scratchOutput.Count() + sizeof(short) <= short.MaxValue))
                Debug.Fail("scratchOutput.Count+sizeof(short)<=short.MaxValue");
            docOut.WriteShort((short)((scratchOutput.Count() + sizeof(short))));
            docOut.WriteShort((short)(numImpactBytes));
            scratchOutput.CopyTo(docOut);
            scratchOutput.Reset();
        }
        else
        {
            docOut.WriteVLong(level1Output.Count);
            level1End = docOut.GetFilePointer() + level1Output.Count();
        }

        level1Output.CopyTo(docOut);
        level1Output.Reset();
        if (!(docOut.GetFilePointer() == level1End))
            Debug.Fail(docOut.GetFilePointer() + " " + level1End);
    }

    internal static void WriteImpacts(Collection<Org.Apache.Lucene.Index.Impact> impacts, Org.Apache.Lucene.Store.DataOutput @out)
    {
        Org.Apache.Lucene.Index.Impact previous = new Org.Apache.Lucene.Index.Impact(0, 0);
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
            if (!(impact.freq > previous.freq))
                Debug.Fail("impact.freq>previous.freq");
            if (!(Long.CompareUnsigned(impact.norm, previous.norm) > 0))
                Debug.Fail("Long.CompareUnsigned(impact.norm,previous.norm)>0");
            int freqDelta = impact.freq - previous.freq - 1;
            long normDelta = impact.norm - previous.norm - 1;
            if (normDelta == 0)
            {
                // most of time, norm only increases by 1, so we can fold everything in a single byte
                @out.WriteVInt(freqDelta << 1);
            }
            else
            {
                @out.WriteVInt((freqDelta << 1) | 1);
                @out.WriteZLong(normDelta);
            }

            previous = impact;
        }
    }

    /// <summary>
    /// Called when we are done adding docs to this term
    /// </summary>
    public override void FinishTerm(BlockTermState _state)
    {
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_state);
        if (!(state.docFreq > 0))
            Debug.Fail("state.docFreq>0");
        // TODO: wasteful we are counting this (counting # docs
        // for this term) in two places?
        if (!(state.docFreq == docCount))
            Debug.Fail(state.docFreq + " vs " + docCount);
        // docFreq == 1, don't write the single docid/freq to a separate file along with a pointer to
        // it.
        int singletonDocID;
        if (state.docFreq == 1)
        {
            // pulse the singleton docid into the term dictionary, freq is implicitly totalTermFreq
            singletonDocID = (int)(docDeltaBuffer[0]) - 1;
        }
        else
        {
            singletonDocID = -1;
            FlushDocBlock(true);
        }

        long lastPosBlockOffset;
        if (writePositions)
        {
            // totalTermFreq is just total number of positions(or payloads, or offsets)
            // associated with current term.
            if (!(state.totalTermFreq != -1))
                Debug.Fail("state.totalTermFreq!=-1");
            if (state.totalTermFreq > BLOCK_SIZE)
            {
                // record file offset for last pos in last block
                lastPosBlockOffset = posOut.GetFilePointer() - posStartFP;
            }
            else
            {
                lastPosBlockOffset = -1;
            }

            if (posBufferUpto > 0)
            {
                if (!(posBufferUpto < BLOCK_SIZE))
                    Debug.Fail("posBufferUpto<BLOCK_SIZE");
                // TODO: should we send offsets/payloads to
                // .pay...?  seems wasteful (have to store extra
                // vLong for low (< BLOCK_SIZE) DF terms = vast vast
                // majority)
                // vInt encode the remaining positions/payloads/offsets:
                // force first payload length to be written
                int lastPayloadLength = -1;
                // force first offset length to be written
                int lastOffsetLength = -1;
                int payloadBytesReadUpto = 0;
                for (int i = 0; i < posBufferUpto; i++)
                {
                    int posDelta = (int)(posDeltaBuffer[i]);
                    if (writePayloads)
                    {
                        int payloadLength = (int)(payloadLengthBuffer[i]);
                        if (payloadLength != lastPayloadLength)
                        {
                            lastPayloadLength = payloadLength;
                            posOut.WriteVInt((posDelta << 1) | 1);
                            posOut.WriteVInt(payloadLength);
                        }
                        else
                        {
                            posOut.WriteVInt(posDelta << 1);
                        }

                        if (payloadLength != 0)
                        {
                            posOut.WriteBytes(payloadBytes, payloadBytesReadUpto, payloadLength);
                            payloadBytesReadUpto += payloadLength;
                        }
                    }
                    else
                    {
                        posOut.WriteVInt(posDelta);
                    }

                    if (writeOffsets)
                    {
                        int delta = (int)(offsetStartDeltaBuffer[i]);
                        int length = (int)(offsetLengthBuffer[i]);
                        if (length == lastOffsetLength)
                        {
                            posOut.WriteVInt(delta << 1);
                        }
                        else
                        {
                            posOut.WriteVInt(delta << 1 | 1);
                            posOut.WriteVInt(length);
                            lastOffsetLength = length;
                        }
                    }
                }

                if (writePayloads)
                {
                    if (!(payloadBytesReadUpto == payloadByteUpto))
                        Debug.Fail("payloadBytesReadUpto==payloadByteUpto");
                    payloadByteUpto = 0;
                }
            }
        }
        else
        {
            lastPosBlockOffset = -1;
        }

        state.docStartFP = docStartFP;
        state.posStartFP = posStartFP;
        state.payStartFP = payStartFP;
        state.singletonDocID = singletonDocID;
        state.lastPosBlockOffset = lastPosBlockOffset;
        docBufferUpto = 0;
        posBufferUpto = 0;
        lastDocID = -1;
        docCount = 0;
    }

    public override void EncodeTerm(Org.Apache.Lucene.Store.DataOutput @out, FieldInfo fieldInfo, BlockTermState _state, bool absolute)
    {
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_state);
        if (absolute)
        {
            lastState = EMPTY_STATE;
            if (!(lastState.docStartFP == 0))
                Debug.Fail("lastState.docStartFP==0");
        }

        if (lastState.singletonDocID != -1 && state.singletonDocID != -1 && state.docStartFP == lastState.docStartFP)
        {
            // With runs of rare values such as ID fields, the increment of pointers in the docs file is
            // often 0.
            // Furthermore some ID schemes like auto-increment IDs or Flake IDs are monotonic, so we
            // encode the delta
            // between consecutive doc IDs to save space.
            long delta = (long)(state.singletonDocID) - lastState.singletonDocID;
            @out.WriteVLong((BitUtil.ZigZagEncode(delta) << 1) | 0x01);
        }
        else
        {
            @out.WriteVLong((state.docStartFP - lastState.docStartFP) << 1);
            if (state.singletonDocID != -1)
            {
                @out.WriteVInt(state.singletonDocID);
            }
        }

        if (writePositions)
        {
            @out.WriteVLong(state.posStartFP - lastState.posStartFP);
            if (writePayloads || writeOffsets)
            {
                @out.WriteVLong(state.payStartFP - lastState.payStartFP);
            }
        }

        if (writePositions)
        {
            if (state.lastPosBlockOffset != -1)
            {
                @out.WriteVLong(state.lastPosBlockOffset);
            }
        }

        lastState = state;
    }

    public override void Dispose()
    {
        // TODO: add a finish() at least to PushBase? DV too...?
        bool success = false;
        try
        {
            if (docOut != null)
            {
                CodecUtil.WriteFooter(docOut);
            }

            if (posOut != null)
            {
                CodecUtil.WriteFooter(posOut);
            }

            if (payOut != null)
            {
                CodecUtil.WriteFooter(payOut);
            }

            if (metaOut != null)
            {
                metaOut.WriteInt(maxNumImpactsAtLevel0);
                metaOut.WriteInt(maxImpactNumBytesAtLevel0);
                metaOut.WriteInt(maxNumImpactsAtLevel1);
                metaOut.WriteInt(maxImpactNumBytesAtLevel1);
                metaOut.WriteLong(docOut.GetFilePointer());
                if (posOut != null)
                {
                    metaOut.WriteLong(posOut.GetFilePointer());
                    if (payOut != null)
                    {
                        metaOut.WriteLong(payOut.GetFilePointer());
                    }
                }

                CodecUtil.WriteFooter(metaOut);
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(metaOut, docOut, posOut, payOut);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(metaOut, docOut, posOut, payOut);
            }

            metaOut = docOut = posOut = payOut = null;
        }
    }
}
