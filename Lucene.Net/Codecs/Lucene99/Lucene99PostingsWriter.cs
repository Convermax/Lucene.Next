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
public sealed class Lucene99PostingsWriter : PushPostingsWriterBase
{
    internal Org.Apache.Lucene.Store.IndexOutput docOut;
    internal Org.Apache.Lucene.Store.IndexOutput posOut;
    internal Org.Apache.Lucene.Store.IndexOutput payOut;
    internal static readonly Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState emptyState = new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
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
    private int lastBlockDocID;
    private long lastBlockPosFP;
    private long lastBlockPayFP;
    private int lastBlockPosBufferUpto;
    private int lastBlockPayloadByteUpto;
    private int lastDocID;
    private int lastPosition;
    private int lastStartOffset;
    private int docCount;
    private readonly PForUtil pforUtil;
    private readonly ForDeltaUtil forDeltaUtil;
    private readonly Lucene99SkipWriter skipWriter;
    private bool fieldHasNorms;
    private NumericDocValues norms;
    private readonly CompetitiveImpactAccumulator competitiveFreqNormAccumulator = new CompetitiveImpactAccumulator();
    /// <summary>
    /// Creates a postings writer
    /// </summary>
    public Lucene99PostingsWriter(SegmentWriteState state)
    {
        string docFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.DOC_EXTENSION);
        docOut = state.directory.CreateOutput(docFileName, state.context);
        Org.Apache.Lucene.Store.IndexOutput posOut = null;
        Org.Apache.Lucene.Store.IndexOutput payOut = null;
        bool success = false;
        try
        {
            CodecUtil.WriteIndexHeader(docOut, DOC_CODEC, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            ForUtil forUtil = new ForUtil();
            forDeltaUtil = new ForDeltaUtil(forUtil);
            pforUtil = new PForUtil(forUtil);
            if (state.fieldInfos.HasProx())
            {
                posDeltaBuffer = new long[BLOCK_SIZE];
                string posFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.POS_EXTENSION);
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
                    string payFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99PostingsFormat.PAY_EXTENSION);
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
                IOUtils.CloseWhileHandlingException(docOut, posOut, payOut);
            }
        }

        docDeltaBuffer = new long[BLOCK_SIZE];
        freqBuffer = new long[BLOCK_SIZE];
        // TODO: should we try skipping every 2/4 blocks...?
        skipWriter = new Lucene99SkipWriter(MAX_SKIP_LEVELS, BLOCK_SIZE, state.segmentInfo.MaxDoc(), docOut, posOut, payOut);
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
        skipWriter.SetField(writePositions, writeOffsets, writePayloads);
        lastState = emptyState;
        fieldHasNorms = fieldInfo.HasNorms();
    }

    public override void StartTerm(NumericDocValues norms)
    {
        docStartFP = docOut.GetFilePointer();
        if (writePositions)
        {
            posStartFP = posOut.GetFilePointer();
            if (writePayloads || writeOffsets)
            {
                payStartFP = payOut.GetFilePointer();
            }
        }

        lastDocID = 0;
        lastBlockDocID = -1;
        skipWriter.ResetSkip();
        this.norms = norms;
        competitiveFreqNormAccumulator.Clear();
    }

    public override void StartDoc(int docID, int termDocFreq)
    {
        // current block.
        if (lastBlockDocID != -1 && docBufferUpto == 0)
        {
            skipWriter.BufferSkip(lastBlockDocID, competitiveFreqNormAccumulator, docCount, lastBlockPosFP, lastBlockPayFP, lastBlockPosBufferUpto, lastBlockPayloadByteUpto);
            competitiveFreqNormAccumulator.Clear();
        }

        int docDelta = docID - lastDocID;
        if (docID < 0 || (docCount > 0 && docDelta <= 0))
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("docs out of order (" + docID + " <= " + lastDocID + " )", docOut);
        }

        docDeltaBuffer[docBufferUpto] = docDelta;
        if (writeFreqs)
        {
            freqBuffer[docBufferUpto] = termDocFreq;
        }

        docBufferUpto++;
        docCount++;
        if (docBufferUpto == BLOCK_SIZE)
        {
            forDeltaUtil.EncodeDeltas(docDeltaBuffer, docOut);
            if (writeFreqs)
            {
                pforUtil.Encode(freqBuffer, docOut);
            }
        }

        lastDocID = docID;
        lastPosition = 0;
        lastStartOffset = 0;
        long norm;
        if (fieldHasNorms)
        {
            bool found = norms.AdvanceExact(docID);
            if (found == false)
            {
                // deleted and will go away on the first merge.
                norm = 1;
            }
            else
            {
                norm = norms.LongValue();
            }
        }
        else
        {
            norm = 1;
        }

        competitiveFreqNormAccumulator.Add(writeFreqs ? termDocFreq : 1, norm);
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
        // write them to skip file.
        if (docBufferUpto == BLOCK_SIZE)
        {
            lastBlockDocID = lastDocID;
            if (posOut != null)
            {
                if (payOut != null)
                {
                    lastBlockPayFP = payOut.GetFilePointer();
                }

                lastBlockPosFP = posOut.GetFilePointer();
                lastBlockPosBufferUpto = posBufferUpto;
                lastBlockPayloadByteUpto = payloadByteUpto;
            }

            docBufferUpto = 0;
        }
    }

    /// <summary>
    /// Called when we are done adding docs to this term
    /// </summary>
    public override void FinishTerm(BlockTermState _state)
    {
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_state);
        // it.
        int singletonDocID;
        if (state.docFreq == 1)
        {
            // pulse the singleton docid into the term dictionary, freq is implicitly totalTermFreq
            singletonDocID = (int)(docDeltaBuffer[0]);
        }
        else
        {
            singletonDocID = -1;
            // Group vInt encode the remaining doc deltas and freqs:
            PostingsUtil.WriteVIntBlock(docOut, docDeltaBuffer, freqBuffer, docBufferUpto, writeFreqs);
        }

        long lastPosBlockOffset;
        if (writePositions)
        {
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
                    payloadByteUpto = 0;
                }
            }
        }
        else
        {
            lastPosBlockOffset = -1;
        }

        long skipOffset;
        if (docCount > BLOCK_SIZE)
        {
            skipOffset = skipWriter.WriteSkip(docOut) - docStartFP;
        }
        else
        {
            skipOffset = -1;
        }

        state.docStartFP = docStartFP;
        state.posStartFP = posStartFP;
        state.payStartFP = payStartFP;
        state.singletonDocID = singletonDocID;
        state.skipOffset = skipOffset;
        state.lastPosBlockOffset = lastPosBlockOffset;
        docBufferUpto = 0;
        posBufferUpto = 0;
        lastDocID = 0;
        docCount = 0;
    }

    public override void EncodeTerm(Org.Apache.Lucene.Store.DataOutput @out, FieldInfo fieldInfo, BlockTermState _state, bool absolute)
    {
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState state = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_state);
        if (absolute)
        {
            lastState = emptyState;
        }

        if (lastState.singletonDocID != -1 && state.singletonDocID != -1 && state.docStartFP == lastState.docStartFP)
        {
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

        if (state.skipOffset != -1)
        {
            @out.WriteVLong(state.skipOffset);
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

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(docOut, posOut, payOut);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(docOut, posOut, payOut);
            }

            docOut = posOut = payOut = null;
        }
    }
}