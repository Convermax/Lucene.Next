using Org.Apache.Lucene.Codecs;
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
public class Lucene99SkipReader : MultiLevelSkipListReader
{
    private long[] docPointer;
    private long[] posPointer;
    private long[] payPointer;
    private int[] posBufferUpto;
    private int[] payloadByteUpto;
    private long lastPosPointer;
    private long lastPayPointer;
    private int lastPayloadByteUpto;
    private long lastDocPointer;
    private int lastPosBufferUpto;
    public Lucene99SkipReader(IndexInput skipStream, int maxSkipLevels, bool hasPos, bool hasOffsets, bool hasPayloads) : base(skipStream, maxSkipLevels, ForUtil.BLOCK_SIZE, 8)
    {
        docPointer = new long[maxSkipLevels];
        if (hasPos)
        {
            posPointer = new long[maxSkipLevels];
            posBufferUpto = new int[maxSkipLevels];
            if (hasPayloads)
            {
                payloadByteUpto = new int[maxSkipLevels];
            }
            else
            {
                payloadByteUpto = null;
            }

            if (hasOffsets || hasPayloads)
            {
                payPointer = new long[maxSkipLevels];
            }
            else
            {
                payPointer = null;
            }
        }
        else
        {
            posPointer = null;
        }
    }

    /// <summary>
    /// Trim original docFreq to tell skipReader read proper number of skip points.
    /// 
    /// <p>Since our definition in Lucene99Skip* is a little different from MultiLevelSkip* This
    /// trimmed docFreq will prevent skipReader from: 1. silly reading a non-existed skip point after
    /// the last block boundary 2. moving into the vInt block
    /// </summary>
    protected virtual int Trim(int df)
    {
        return df % ForUtil.BLOCK_SIZE == 0 ? df - 1 : df;
    }

    public virtual void Init(long skipPointer, long docBasePointer, long posBasePointer, long payBasePointer, int df)
    {
        base.Init(skipPointer, Trim(df));
        lastDocPointer = docBasePointer;
        lastPosPointer = posBasePointer;
        lastPayPointer = payBasePointer;
        DummyArrays.Fill(docPointer, docBasePointer);
        if (posPointer != null)
        {
            DummyArrays.Fill(posPointer, posBasePointer);
            if (payPointer != null)
            {
                DummyArrays.Fill(payPointer, payBasePointer);
            }
        }
        else
        {
        }
    }

    /// <summary>
    /// Returns the doc pointer of the doc to which the last call of {@link
    /// MultiLevelSkipListReader#skipTo(int)} has skipped.
    /// </summary>
    public virtual long GetDocPointer()
    {
        return lastDocPointer;
    }

    public virtual long GetPosPointer()
    {
        return lastPosPointer;
    }

    public virtual int GetPosBufferUpto()
    {
        return lastPosBufferUpto;
    }

    public virtual long GetPayPointer()
    {
        return lastPayPointer;
    }

    public virtual int GetPayloadByteUpto()
    {
        return lastPayloadByteUpto;
    }

    public virtual int GetNextSkipDoc()
    {
        return skipDoc[0];
    }

    protected override void SeekChild(int level)
    {
        base.SeekChild(level);
        docPointer[level] = lastDocPointer;
        if (posPointer != null)
        {
            posPointer[level] = lastPosPointer;
            posBufferUpto[level] = lastPosBufferUpto;
            if (payloadByteUpto != null)
            {
                payloadByteUpto[level] = lastPayloadByteUpto;
            }

            if (payPointer != null)
            {
                payPointer[level] = lastPayPointer;
            }
        }
    }

    protected override void SetLastSkipData(int level)
    {
        base.SetLastSkipData(level);
        lastDocPointer = docPointer[level];
        if (posPointer != null)
        {
            lastPosPointer = posPointer[level];
            lastPosBufferUpto = posBufferUpto[level];
            if (payPointer != null)
            {
                lastPayPointer = payPointer[level];
            }

            if (payloadByteUpto != null)
            {
                lastPayloadByteUpto = payloadByteUpto[level];
            }
        }
    }

    protected override int ReadSkipData(int level, IndexInput skipStream)
    {
        int delta = skipStream.ReadVInt();
        docPointer[level] += skipStream.ReadVLong();
        if (posPointer != null)
        {
            posPointer[level] += skipStream.ReadVLong();
            posBufferUpto[level] = skipStream.ReadVInt();
            if (payloadByteUpto != null)
            {
                payloadByteUpto[level] = skipStream.ReadVInt();
            }

            if (payPointer != null)
            {
                payPointer[level] += skipStream.ReadVLong();
            }
        }

        ReadImpacts(level, skipStream);
        return delta;
    }

    // The default impl skips impacts
    protected virtual void ReadImpacts(int level, IndexInput skipStream)
    {
        skipStream.SkipBytes(skipStream.ReadVInt());
    }
}