using Lucene.Store;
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

namespace Lucene.Util.Packed;
internal sealed class PackedWriter : PackedInts.Writer
{
    internal bool finished;
    internal readonly PackedInts.Format format;
    internal readonly BulkOperation encoder;
    internal readonly byte[] nextBlocks;
    internal readonly long[] nextValues;
    internal readonly int iterations;
    internal int off;
    internal int written;
    internal PackedWriter(PackedInts.Format format, Lucene.Store.DataOutput @out, int valueCount, int bitsPerValue, int mem) : base(@out, valueCount, bitsPerValue)
    {
        this.format = format;
        encoder = BulkOperation.Of(format, bitsPerValue);
        iterations = encoder.ComputeIterations(valueCount, mem);
        nextBlocks = new byte[iterations * encoder.ByteBlockCount()];
        nextValues = new long[iterations * encoder.ByteValueCount()];
        off = 0;
        written = 0;
        finished = false;
    }

    public override PackedInts.Format GetFormat()
    {
        return format;
    }

    public override void Add(long v)
    {
        if (Asserts.Enabled && !(PackedInts.UnsignedBitsRequired(v) <= bitsPerValue))
            throw new InvalidOperationException("PackedInts.UnsignedBitsRequired(v)<=bitsPerValue");
        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        if (valueCount != -1 && written >= valueCount)
        {
            throw new System.IO.EndOfStreamException("Writing past end of stream");
        }

        nextValues[off++] = v;
        if (off == nextValues.Length)
        {
            Flush();
        }

        ++written;
    }

    public override void Finish()
    {
        if (Asserts.Enabled && !(!finished))
            throw new InvalidOperationException("!finished");
        if (valueCount != -1)
        {
            while (written < valueCount)
            {
                Add(0L);
            }
        }

        Flush();
        finished = true;
    }

    private void Flush()
    {
        encoder.Encode(nextValues, 0, nextBlocks, 0, iterations);
        int blockCount = (int)(format.ByteCount(PackedInts.VERSION_CURRENT, off, bitsPerValue));
        @out.WriteBytes(nextBlocks, blockCount);
        DummyArrays.Fill(nextValues, 0L);
        off = 0;
    }

    public override int Ord()
    {
        return written - 1;
    }
}