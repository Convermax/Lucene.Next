using static Org.Apache.Lucene.Util.Packed.PackedInts;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Packed;
internal abstract class AbstractBlockPackedWriter
{
    internal static readonly int MIN_BLOCK_SIZE = 64;
    internal static readonly int MAX_BLOCK_SIZE = 1 << (30 - 3);
    internal static readonly int MIN_VALUE_EQUALS_0 = 1 << 0;
    internal static readonly int BPV_SHIFT = 1;
    // same as DataOutput.writeVLong but accepts negative values
    internal static void WriteVLong(Org.Apache.Lucene.Store.DataOutput @out, long i)
    {
        int k = 0;
        while ((i & ~0x7FL) != 0L && k++ < 8)
        {
            @out.WriteByte((byte)(((i & 0x7FL) | 0x80L)));
            i >>>= 7;
        }

        @out.WriteByte((byte)(i));
    }

    protected Org.Apache.Lucene.Store.DataOutput @out;
    protected readonly long[] values;
    protected byte[] blocks;
    protected int off;
    protected long ord;
    protected bool finished;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a multiple of <code>64</code></param>
    protected AbstractBlockPackedWriter(Org.Apache.Lucene.Store.DataOutput @out, int blockSize)
    {
        CheckBlockSize(blockSize, MIN_BLOCK_SIZE, MAX_BLOCK_SIZE);
        Reset(@out);
        values = new long[blockSize];
    }

    /// <summary>
    /// Reset this writer to wrap <code>out</code>. The block size remains unchanged.
    /// </summary>
    public virtual void Reset(Org.Apache.Lucene.Store.DataOutput @out)
    {
        if (!(@out != null))
            Debug.Fail("@out!=null");
        this.@out = @out;
        off = 0;
        ord = 0L;
        finished = false;
    }

    private void CheckNotFinished()
    {
        if (finished)
        {
            throw new InvalidOperationException("Already finished");
        }
    }

    /// <summary>
    /// Append a new long.
    /// </summary>
    public virtual void Add(long l)
    {
        CheckNotFinished();
        if (off == values.Length)
        {
            Flush();
        }

        values[off++] = l;
        ++ord;
    }

    // For testing only
    internal virtual void AddBlockOfZeros()
    {
        CheckNotFinished();
        if (off != 0 && off != values.Length)
        {
            throw new InvalidOperationException("" + off);
        }

        if (off == values.Length)
        {
            Flush();
        }

        DummyArrays.Fill(values, 0);
        off = values.Length;
        ord += values.Length;
    }

    /// <summary>
    /// Flush all buffered data to disk. This instance is not usable anymore after this method has been
    /// called until {@link #reset(DataOutput)} has been called.
    /// </summary>
    public virtual void Finish()
    {
        CheckNotFinished();
        if (off > 0)
        {
            Flush();
        }

        finished = true;
    }

    /// <summary>
    /// Return the number of values which have been added.
    /// </summary>
    public virtual long Ord()
    {
        return ord;
    }

    protected abstract void Flush();
    protected void WriteValues(int bitsRequired)
    {
        PackedInts.Encoder encoder = PackedInts.GetEncoder(PackedInts.Format.PACKED, PackedInts.VERSION_CURRENT, bitsRequired);
        int iterations = values.Length / encoder.ByteValueCount();
        int blockSize = encoder.ByteBlockCount() * iterations;
        if (blocks == null || blocks.Length < blockSize)
        {
            blocks = new byte[blockSize];
        }

        if (off < values.Length)
        {
            DummyArrays.Fill(values, off, values.Length, 0L);
        }

        encoder.Encode(values, 0, blocks, 0, iterations);
        int blockCount = (int)(PackedInts.Format.PACKED.ByteCount(PackedInts.VERSION_CURRENT, off, bitsRequired));
        @out.WriteBytes(blocks, blockCount);
    }
}