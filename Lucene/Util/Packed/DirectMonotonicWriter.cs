using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Util.Packed;
public sealed class DirectMonotonicWriter
{
    public static readonly int MIN_BLOCK_SHIFT = 2;
    public static readonly int MAX_BLOCK_SHIFT = 22;
    internal readonly Lucene.Store.IndexOutput meta;
    internal readonly Lucene.Store.IndexOutput data;
    internal readonly long numValues;
    internal readonly long baseDataPointer;
    internal readonly long[] buffer;
    internal int bufferSize;
    internal long count;
    internal bool finished;
    internal DirectMonotonicWriter(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput dataOut, long numValues, int blockShift)
    {
        if (blockShift < MIN_BLOCK_SHIFT || blockShift > MAX_BLOCK_SHIFT)
        {
            throw new ArgumentException("blockShift must be in [" + MIN_BLOCK_SHIFT + "-" + MAX_BLOCK_SHIFT + "], got " + blockShift);
        }

        if (numValues < 0)
        {
            throw new ArgumentException("numValues can't be negative, got " + numValues.ToString(CultureInfo.InvariantCulture));
        }

        long numBlocks = numValues == 0 ? 0 : ((numValues - 1) >>> blockShift) + 1;
        if (numBlocks > ArrayUtil.MAX_ARRAY_LENGTH)
        {
            throw new ArgumentException("blockShift is too low for the provided number of values: blockShift=" + blockShift + ", numValues=" + numValues + ", MAX_ARRAY_LENGTH=" + ArrayUtil.MAX_ARRAY_LENGTH);
        }

        this.meta = metaOut;
        this.data = dataOut;
        this.numValues = numValues;
        int blockSize = 1 << blockShift;
        this.buffer = new long[(int)(Math.Min(numValues, blockSize))];
        this.bufferSize = 0;
        this.baseDataPointer = dataOut.GetFilePointer();
    }

    private void Flush()
    {
        if (Asserts.Enabled && !(bufferSize != 0))
            throw new InvalidOperationException("bufferSize!=0");
        float avgInc = (float)(((double)((buffer[bufferSize - 1] - buffer[0])) / Math.Max(1, bufferSize - 1)));
        long min = long.MaxValue;
        for (int i = 0; i < bufferSize; ++i)
        {
            long expected = (long)((avgInc * (long)(i)));
            buffer[i] -= expected;
            min = Math.Min(buffer[i], min);
        }

        long maxDelta = 0;
        for (int i = 0; i < bufferSize; ++i)
        {
            buffer[i] -= min;
            // use | will change nothing when it comes to computing required bits
            // but has the benefit of working fine with negative values too
            // (in case of overflow)
            maxDelta |= buffer[i];
        }

        meta.WriteLong(min);
        meta.WriteInt(FloatUtils.FloatToIntBits(avgInc));
        meta.WriteLong(data.GetFilePointer() - baseDataPointer);
        if (maxDelta == 0)
        {
            meta.WriteByte((byte)(0));
        }
        else
        {
            int bitsRequired = DirectWriter.UnsignedBitsRequired(maxDelta);
            DirectWriter writer = DirectWriter.GetInstance(data, bufferSize, bitsRequired);
            for (int i = 0; i < bufferSize; ++i)
            {
                writer.Add(buffer[i]);
            }

            writer.Finish();
            meta.WriteByte((byte)(bitsRequired));
        }

        bufferSize = 0;
    }

    internal long previous = long.MinValue;
    /// <summary>
    /// Write a new value. Note that data might not make it to storage until {@link #finish()} is
    /// called.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if values don't come in order</exception>
    public void Add(long v)
    {
        if (v < previous)
        {
            throw new ArgumentException("Values do not come in order: " + previous + ", " + v);
        }

        if (bufferSize == buffer.Length)
        {
            Flush();
        }

        buffer[bufferSize++] = v;
        previous = v;
        count++;
    }

    /// <summary>
    /// This must be called exactly once after all values have been {@link #add(long) added}.
    /// </summary>
    public void Finish()
    {
        if (count != numValues)
        {
            throw new InvalidOperationException("Wrong number of values added, expected: " + numValues + ", got: " + count);
        }

        if (finished)
        {
            throw new InvalidOperationException("#finish has been called already");
        }

        if (bufferSize > 0)
        {
            Flush();
        }

        finished = true;
    }

    /// <summary>
    /// Returns an instance suitable for encoding {@code numValues} into monotonic blocks of
    /// 2<sup>{@code blockShift}</sup> values. Metadata will be written to {@code metaOut} and actual
    /// data to {@code dataOut}.
    /// </summary>
    public static DirectMonotonicWriter GetInstance(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput dataOut, long numValues, int blockShift)
    {
        return new DirectMonotonicWriter(metaOut, dataOut, numValues, blockShift);
    }
}