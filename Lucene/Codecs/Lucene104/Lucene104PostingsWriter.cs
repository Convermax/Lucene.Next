using static Lucene.Codecs.Lucene104.Lucene104PostingsFormat;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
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
using System.Globalization;

namespace Lucene.Codecs.Lucene104;
public class Lucene104PostingsWriter : PushPostingsWriterBase
{
    internal static readonly IntBlockTermState EMPTY_STATE = new IntBlockTermState();
    private readonly int version;
    internal Lucene.Store.IndexOutput metaOut;
    internal Lucene.Store.IndexOutput docOut;
    internal Lucene.Store.IndexOutput posOut;
    internal Lucene.Store.IndexOutput payOut;
    internal IntBlockTermState lastState;
    // Holds starting file pointers for current term:
    private long docStartFP;
    private long posStartFP;
    private long payStartFP;
    internal readonly int[] docDeltaBuffer;
    internal readonly int[] freqBuffer;
    private int docBufferUpto;
    internal readonly int[] posDeltaBuffer;
    internal readonly int[] payloadLengthBuffer;
    internal readonly int[] offsetStartDeltaBuffer;
    internal readonly int[] offsetLengthBuffer;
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
    private readonly ForUtil forUtil;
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
    /// Reusable FixedBitSet, for dense blocks that are more efficiently stored by storing them as a
    /// bit set than as packed deltas.
    /// </summary>
     // Since we use a bit set when it's more storage-efficient, the bit set cannot have more than
    // BLOCK_SIZE*32 bits, which is the maximum possible storage requirement with FOR.
    private readonly FixedBitSet spareBitSet = new FixedBitSet(BLOCK_SIZE * (sizeof(int) * 8));
    /// <summary>
    /// Sole public constructor.
    /// </summary>
    public Lucene104PostingsWriter(SegmentWriteState state) : this(state, Lucene104PostingsFormat.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructor that takes a version.
    /// </summary>
    internal Lucene104PostingsWriter(SegmentWriteState state, int version)
    {
        this.version = version;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104PostingsFormat.META_EXTENSION);
        string docFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104PostingsFormat.DOC_EXTENSION);
        metaOut = state.directory.CreateOutput(metaFileName, state.context);
        Lucene.Store.IndexOutput posOut = null;
        Lucene.Store.IndexOutput payOut = null;
        try
        {
            docOut = state.directory.CreateOutput(docFileName, state.context);
            CodecUtil.WriteIndexHeader(metaOut, META_CODEC, version, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(docOut, DOC_CODEC, version, state.segmentInfo.GetId(), state.segmentSuffix);
            forUtil = new ForUtil();
            pforUtil = new PForUtil(forUtil);
            if (state.fieldInfos.HasProx())
            {
                posDeltaBuffer = new int[BLOCK_SIZE];
                string posFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104PostingsFormat.POS_EXTENSION);
                posOut = state.directory.CreateOutput(posFileName, state.context);
                CodecUtil.WriteIndexHeader(posOut, POS_CODEC, version, state.segmentInfo.GetId(), state.segmentSuffix);
                if (state.fieldInfos.HasPayloads())
                {
                    payloadBytes = new byte[128];
                    payloadLengthBuffer = new int[BLOCK_SIZE];
                }
                else
                {
                    payloadBytes = null;
                    payloadLengthBuffer = null;
                }

                if (state.fieldInfos.HasOffsets())
                {
                    offsetStartDeltaBuffer = new int[BLOCK_SIZE];
                    offsetLengthBuffer = new int[BLOCK_SIZE];
                }
                else
                {
                    offsetStartDeltaBuffer = null;
                    offsetLengthBuffer = null;
                }

                if (state.fieldInfos.HasPayloads() || state.fieldInfos.HasOffsets())
                {
                    string payFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104PostingsFormat.PAY_EXTENSION);
                    payOut = state.directory.CreateOutput(payFileName, state.context);
                    CodecUtil.WriteIndexHeader(payOut, PAY_CODEC, version, state.segmentInfo.GetId(), state.segmentSuffix);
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
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, metaOut, docOut, posOut, payOut);
            throw;
        }

        docDeltaBuffer = new int[BLOCK_SIZE];
        freqBuffer = new int[BLOCK_SIZE];
    }

    public override IntBlockTermState NewTermState()
    {
        return new IntBlockTermState();
    }

    public override void Init(Lucene.Store.IndexOutput termsOut, SegmentWriteState state)
    {
        CodecUtil.WriteIndexHeader(termsOut, TERMS_CODEC, version, state.segmentInfo.GetId(), state.segmentSuffix);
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
            throw new Lucene.Index.CorruptIndexException("docs out of order (" + docID + " <= " + lastDocID + " )", docOut);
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
                    if (Asserts.Enabled && !(norm != 0))
                        throw new InvalidOperationException(Convert.ToString(docID, CultureInfo.InvariantCulture));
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
            throw new Lucene.Index.CorruptIndexException("position=" + position + " is too large (> IndexWriter.MAX_POSITION=" + IndexWriter.MAX_POSITION + ")", docOut);
        }

        if (position < 0)
        {
            throw new Lucene.Index.CorruptIndexException("position=" + position + " is < 0", docOut);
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
            if (Asserts.Enabled && !(startOffset >= lastStartOffset))
                throw new InvalidOperationException("startOffset>=lastStartOffset");
            if (Asserts.Enabled && !(endOffset >= startOffset))
                throw new InvalidOperationException("endOffset>=startOffset");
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
    internal static void WriteVInt15(Lucene.Store.DataOutput @out, int v)
    {
        if (Asserts.Enabled && !(v >= 0))
            throw new InvalidOperationException("v>=0");
        WriteVLong15(@out, v);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#writeVInt15(DataOutput, int)</remarks>
    internal static void WriteVLong15(Lucene.Store.DataOutput @out, long v)
    {
        if (Asserts.Enabled && !(v >= 0))
            throw new InvalidOperationException("v>=0");
        if ((v & ~0x7FFFL) == 0)
        {
            @out.WriteShort((short)(v));
        }
        else
        {
            @out.WriteShort((short)((0x8000L | (v & 0x7FFFL))));
            @out.WriteVLong(v >> 15);
        }
    }

    private void FlushDocBlock(bool finishTerm)
    {
        if (Asserts.Enabled && !(docBufferUpto != 0))
            throw new InvalidOperationException("docBufferUpto!=0");
        if (docBufferUpto < BLOCK_SIZE)
        {
            if (Asserts.Enabled && !(finishTerm))
                throw new InvalidOperationException("finishTerm");
            PostingsUtil.WriteVIntBlock(level0Output, docDeltaBuffer, freqBuffer, docBufferUpto, writeFreqs);
        }
        else
        {
            if (writeFreqs)
            {
                IReadOnlyList<Impact> impacts = level0FreqNormAccumulator.GetCompetitiveFreqNormPairs();
                if (impacts.Count > maxNumImpactsAtLevel0)
                {
                    maxNumImpactsAtLevel0 = impacts.Count;
                }

                WriteImpacts(impacts, scratchOutput);
                if (Asserts.Enabled && !(level0Output.Size() == 0))
                    throw new InvalidOperationException("level0Output.Count==0");
                if (scratchOutput.Size() > maxImpactNumBytesAtLevel0)
                {
                    maxImpactNumBytesAtLevel0 =checked((int)scratchOutput.Size());
                }

                level0Output.WriteVLong(scratchOutput.Size());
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

            long numSkipBytes = level0Output.Size();
            // Now we need to decide whether to encode block deltas as packed integers (FOR) or unary
            // codes (bit set). FOR makes #nextDoc() a bit faster while the bit set approach makes
            // #advance() usually faster and #intoBitSet() much faster. In the end, we make the decision
            // based on storage requirements, picking the bit set approach whenever it's more
            // storage-efficient than the next number of bits per value (which effectively slightly biases
            // towards the bit set approach).
            int or = 0;
            foreach (int i in docDeltaBuffer)
            {
                or |= i;
            }

            if (Asserts.Enabled && !(or != 0))
                throw new InvalidOperationException("or!=0");
            int bitsPerValue = PackedInts.BitsRequired(or);
            int docRange = lastDocID - level0LastDocID;
            if (Asserts.Enabled && !(docRange == DummyArrays.Stream(docDeltaBuffer).Sum()))
                throw new InvalidOperationException("docRange==Arrays.Stream(docDeltaBuffer).Sum()");
            int numBitSetLongs = FixedBitSet.Bits2words(docRange);
            int numBitsNextBitsPerValue = Math.Min((sizeof(int) * 8), bitsPerValue + 1) * BLOCK_SIZE;
            if (docRange == BLOCK_SIZE)
            {
                level0Output.WriteByte((byte)(0));
            }
            else if (numBitsNextBitsPerValue <= (numBitSetLongs * (sizeof(long) * 8)))
            {
                level0Output.WriteByte((byte)(bitsPerValue));
                forUtil.Encode(docDeltaBuffer, bitsPerValue, level0Output);
            }
            else
            {
                // Storing doc deltas is more efficient using unary coding (ie. storing doc IDs as a bit
                // set)
                spareBitSet.Clear(0, numBitSetLongs << 6);
                int s = -1;
                foreach (int i in docDeltaBuffer)
                {
                    s += i;
                    spareBitSet.Set(s);
                }

                // We never use the bit set encoding when it requires more than (sizeof(int) * 8)=32 bits per
                // value. So the bit set cannot have more than BLOCK_SIZE * (sizeof(int) * 8) / (sizeof(long) * 8) = 128
                // longs, which fits on a byte.
                if (Asserts.Enabled && !(numBitSetLongs <= BLOCK_SIZE / 2))
                    throw new InvalidOperationException("numBitSetLongs<=BLOCK_SIZE/2");
                level0Output.WriteByte((byte)(-numBitSetLongs));
                for (int i = 0; i < numBitSetLongs; ++i)
                {
                    level0Output.WriteLong(spareBitSet.GetBits()[i]);
                }
            }

            if (writeFreqs)
            {
                pforUtil.Encode(freqBuffer, level0Output);
            }

            // docID - lastBlockDocID is at least 256, so it can never fit a single byte with a vint
            // Even if we subtracted 256, only extremely dense blocks would be eligible to a single byte
            // so let's go with 2 bytes right away
            WriteVInt15(scratchOutput, docID - level0LastDocID);
            WriteVLong15(scratchOutput, level0Output.Size());
            numSkipBytes += scratchOutput.Size();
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
        long level1End;
        if (writeFreqs)
        {
            IReadOnlyList<Impact> impacts = level1CompetitiveFreqNormAccumulator.GetCompetitiveFreqNormPairs();
            if (impacts.Count > maxNumImpactsAtLevel1)
            {
                maxNumImpactsAtLevel1 = impacts.Count;
            }

            WriteImpacts(impacts, scratchOutput);
            long numImpactBytes = scratchOutput.Size();
            if (numImpactBytes > maxImpactNumBytesAtLevel1)
            {
                maxImpactNumBytesAtLevel1 = checked((int)numImpactBytes);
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

            long level1Len = 2 * sizeof(short) + scratchOutput.Size() + level1Output.Size();
            docOut.WriteVLong(level1Len);
            level1End = docOut.GetFilePointer() + level1Len;
            // There are at most 256 impacts, that require at most 2 bytes each
            if (Asserts.Enabled && !(numImpactBytes <= short.MaxValue))
                throw new InvalidOperationException("numImpactBytes<=short.MaxValue");
            // Like impacts plus a few vlongs, still way under the max short value
            if (Asserts.Enabled && !(scratchOutput.Size() + sizeof(short) <= short.MaxValue))
                throw new InvalidOperationException("scratchOutput.Count+sizeof(short)<=short.MaxValue");
            docOut.WriteShort((short)((scratchOutput.Size() + sizeof(short))));
            docOut.WriteShort((short)(numImpactBytes));
            scratchOutput.CopyTo(docOut);
            scratchOutput.Reset();
        }
        else
        {
            docOut.WriteVLong(level1Output.Size());
            level1End = docOut.GetFilePointer() + level1Output.Size();
        }

        level1Output.CopyTo(docOut);
        level1Output.Reset();
        if (Asserts.Enabled && !(docOut.GetFilePointer() == level1End))
            throw new InvalidOperationException(docOut.GetFilePointer() + " " + level1End);
    }

    internal static void WriteImpacts(IReadOnlyList<Impact> impacts, Lucene.Store.DataOutput @out)
    {
        Impact previous = new Impact(0, 0);
        foreach (Impact impact in impacts)
        {
            if (Asserts.Enabled && !(impact.freq > previous.freq))
                throw new InvalidOperationException("impact.freq>previous.freq");
            if (Asserts.Enabled && !(LongUtils.CompareUnsigned(impact.norm, previous.norm) > 0))
                throw new InvalidOperationException("Long.CompareUnsigned(impact.norm,previous.norm)>0");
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
        IntBlockTermState state = (IntBlockTermState)(_state);
        if (Asserts.Enabled && !(state.docFreq > 0))
            throw new InvalidOperationException("state.docFreq>0");
        // TODO: wasteful we are counting this (counting # docs
        // for this term) in two places?
        if (Asserts.Enabled && !(state.docFreq == docCount))
            throw new InvalidOperationException(state.docFreq + " vs " + docCount);
        // docFreq == 1, don't write the single docid/freq to a separate file along with a pointer to
        // it.
        int singletonDocID;
        if (state.docFreq == 1)
        {
            // pulse the singleton docid into the term dictionary, freq is implicitly totalTermFreq
            singletonDocID = docDeltaBuffer[0] - 1;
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
            if (Asserts.Enabled && !(state.totalTermFreq != -1))
                throw new InvalidOperationException("state.totalTermFreq!=-1");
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
                if (Asserts.Enabled && !(posBufferUpto < BLOCK_SIZE))
                    throw new InvalidOperationException("posBufferUpto<BLOCK_SIZE");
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
                    int posDelta = posDeltaBuffer[i];
                    if (writePayloads)
                    {
                        int payloadLength = payloadLengthBuffer[i];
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
                        int delta = offsetStartDeltaBuffer[i];
                        int length = offsetLengthBuffer[i];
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
                    if (Asserts.Enabled && !(payloadBytesReadUpto == payloadByteUpto))
                        throw new InvalidOperationException("payloadBytesReadUpto==payloadByteUpto");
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

    public override void EncodeTerm(Lucene.Store.DataOutput @out, FieldInfo fieldInfo, BlockTermState _state, bool absolute)
    {
        IntBlockTermState state = (IntBlockTermState)(_state);
        if (absolute)
        {
            lastState = EMPTY_STATE;
            if (Asserts.Enabled && !(lastState.docStartFP == 0))
                throw new InvalidOperationException("lastState.docStartFP==0");
        }

        if (lastState.singletonDocID != -1 && state.singletonDocID != -1 && state.docStartFP == lastState.docStartFP)
        {
            // With runs of rare values such as ID fields, the increment of pointers in the docs file is
            // often 0.
            // Furthermore some ID schemes like auto-increment IDs or Flake IDs are monotonic, so we
            // encode the delta
            // between consecutive doc IDs to save space.
            long delta = (long)(state.singletonDocID) - lastState.singletonDocID;
            @out.WriteVLong((BitUtil.ZigZagEncode(delta) << 1) | 0x01L);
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
        try
        {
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
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, metaOut, docOut, posOut, payOut);
                throw;
            }

            IOUtils.Dispose(metaOut, docOut, posOut, payOut);
        }
        finally
        {
            metaOut = docOut = posOut = payOut = null;
        }
    }
}
