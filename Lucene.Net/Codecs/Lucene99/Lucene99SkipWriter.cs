using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
public sealed class Lucene99SkipWriter : MultiLevelSkipListWriter
{
    private int[] lastSkipDoc;
    private long[] lastSkipDocPointer;
    private long[] lastSkipPosPointer;
    private long[] lastSkipPayPointer;
    private readonly Org.Apache.Lucene.Store.IndexOutput docOut;
    private readonly Org.Apache.Lucene.Store.IndexOutput posOut;
    private readonly Org.Apache.Lucene.Store.IndexOutput payOut;
    private int curDoc;
    private long curDocPointer;
    private long curPosPointer;
    private long curPayPointer;
    private int curPosBufferUpto;
    private int curPayloadByteUpto;
    private CompetitiveImpactAccumulator[] curCompetitiveFreqNorms;
    private bool fieldHasPositions;
    private bool fieldHasOffsets;
    private bool fieldHasPayloads;
    public Lucene99SkipWriter(int maxSkipLevels, int blockSize, int docCount, Org.Apache.Lucene.Store.IndexOutput docOut, Org.Apache.Lucene.Store.IndexOutput posOut, Org.Apache.Lucene.Store.IndexOutput payOut) : base(blockSize, 8, maxSkipLevels, docCount)
    {
        this.docOut = docOut;
        this.posOut = posOut;
        this.payOut = payOut;
        lastSkipDoc = new int[maxSkipLevels];
        lastSkipDocPointer = new long[maxSkipLevels];
        if (posOut != null)
        {
            lastSkipPosPointer = new long[maxSkipLevels];
            if (payOut != null)
            {
                lastSkipPayPointer = new long[maxSkipLevels];
            }
        }

        curCompetitiveFreqNorms = new CompetitiveImpactAccumulator[maxSkipLevels];
        for (int i = 0; i < maxSkipLevels; ++i)
        {
            curCompetitiveFreqNorms[i] = new CompetitiveImpactAccumulator();
        }
    }

    public void SetField(bool fieldHasPositions, bool fieldHasOffsets, bool fieldHasPayloads)
    {
        this.fieldHasPositions = fieldHasPositions;
        this.fieldHasOffsets = fieldHasOffsets;
        this.fieldHasPayloads = fieldHasPayloads;
    }

    // away the previous pointers, and lazy-init only if we need to buffer skip data for the term.
    private bool initialized;
    internal long lastDocFP;
    internal long lastPosFP;
    internal long lastPayFP;
    public override void ResetSkip()
    {
        lastDocFP = docOut.GetFilePointer();
        if (fieldHasPositions)
        {
            lastPosFP = posOut.GetFilePointer();
            if (fieldHasOffsets || fieldHasPayloads)
            {
                lastPayFP = payOut.GetFilePointer();
            }
        }

        if (initialized)
        {
            foreach (CompetitiveImpactAccumulator acc in curCompetitiveFreqNorms)
            {
                acc.Clear();
            }
        }

        initialized = false;
    }

    private void InitSkip()
    {
        if (!initialized)
        {
            base.ResetSkip();
            DummyArrays.Fill(lastSkipDoc, 0);
            DummyArrays.Fill(lastSkipDocPointer, lastDocFP);
            if (fieldHasPositions)
            {
                DummyArrays.Fill(lastSkipPosPointer, lastPosFP);
                if (fieldHasOffsets || fieldHasPayloads)
                {
                    DummyArrays.Fill(lastSkipPayPointer, lastPayFP);
                }
            }

            initialized = true;
        }
    }

    /// <summary>
    /// Sets the values for the current skip data.
    /// </summary>
    public void BufferSkip(int doc, CompetitiveImpactAccumulator competitiveFreqNorms, int numDocs, long posFP, long payFP, int posBufferUpto, int payloadByteUpto)
    {
        InitSkip();
        this.curDoc = doc;
        this.curDocPointer = docOut.GetFilePointer();
        this.curPosPointer = posFP;
        this.curPayPointer = payFP;
        this.curPosBufferUpto = posBufferUpto;
        this.curPayloadByteUpto = payloadByteUpto;
        this.curCompetitiveFreqNorms[0].Copy(competitiveFreqNorms);
        BufferSkip(numDocs);
    }

    private readonly ByteBuffersDataOutput freqNormOut = ByteBuffersDataOutput.NewResettableInstance();
    protected override void WriteSkipData(int level, Org.Apache.Lucene.Store.DataOutput skipBuffer)
    {
        int delta = curDoc - lastSkipDoc[level];
        skipBuffer.WriteVInt(delta);
        lastSkipDoc[level] = curDoc;
        skipBuffer.WriteVLong(curDocPointer - lastSkipDocPointer[level]);
        lastSkipDocPointer[level] = curDocPointer;
        if (fieldHasPositions)
        {
            skipBuffer.WriteVLong(curPosPointer - lastSkipPosPointer[level]);
            lastSkipPosPointer[level] = curPosPointer;
            skipBuffer.WriteVInt(curPosBufferUpto);
            if (fieldHasPayloads)
            {
                skipBuffer.WriteVInt(curPayloadByteUpto);
            }

            if (fieldHasOffsets || fieldHasPayloads)
            {
                skipBuffer.WriteVLong(curPayPointer - lastSkipPayPointer[level]);
                lastSkipPayPointer[level] = curPayPointer;
            }
        }

        CompetitiveImpactAccumulator competitiveFreqNorms = curCompetitiveFreqNorms[level];
        if (level + 1 < numberOfSkipLevels)
        {
            curCompetitiveFreqNorms[level + 1].AddAll(competitiveFreqNorms);
        }

        WriteImpacts(competitiveFreqNorms, freqNormOut);
        skipBuffer.WriteVInt(Math.ToIntExact(freqNormOut.Count));
        freqNormOut.CopyTo(skipBuffer);
        freqNormOut.Reset();
        competitiveFreqNorms.Clear();
    }

    public static void WriteImpacts(CompetitiveImpactAccumulator acc, Org.Apache.Lucene.Store.DataOutput @out)
    {
        Collection<Org.Apache.Lucene.Index.Impact> impacts = acc.GetCompetitiveFreqNormPairs();
        Org.Apache.Lucene.Index.Impact previous = new Org.Apache.Lucene.Index.Impact(0, 0);
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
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
}