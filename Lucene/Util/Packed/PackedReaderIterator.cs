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

namespace Lucene.Util.Packed;
internal sealed class PackedReaderIterator : PackedInts.ReaderIteratorImpl
{
    internal readonly int packedIntsVersion;
    internal readonly PackedInts.Format format;
    internal readonly BulkOperation bulkOperation;
    internal readonly byte[] nextBlocks;
    internal readonly LongsRef nextValues;
    internal readonly int iterations;
    internal int position;
    internal PackedReaderIterator(PackedInts.Format format, int packedIntsVersion, int valueCount, int bitsPerValue, Lucene.Store.DataInput @in, int mem) : base(valueCount, bitsPerValue, @in)
    {
        this.format = format;
        this.packedIntsVersion = packedIntsVersion;
        bulkOperation = BulkOperation.Of(format, bitsPerValue);
        iterations = bulkOperation.ComputeIterations(valueCount, mem);
        if (Asserts.Enabled && !(valueCount == 0 || iterations > 0))
            throw new InvalidOperationException("valueCount==0||iterations>0");
        nextBlocks = new byte[iterations * bulkOperation.ByteBlockCount()];
        nextValues = new LongsRef(new long[iterations * bulkOperation.ByteValueCount()], 0, 0);
        nextValues.offset = nextValues.longs.Length;
        position = -1;
    }

    public override LongsRef Next(int count)
    {
        if (Asserts.Enabled && !(nextValues.length >= 0))
            throw new InvalidOperationException("nextValues.length>=0");
        if (Asserts.Enabled && !(count > 0))
            throw new InvalidOperationException("count>0");
        if (Asserts.Enabled && !(nextValues.offset + nextValues.length <= nextValues.longs.Length))
            throw new InvalidOperationException("nextValues.offset+nextValues.length<=nextValues.longs.length");
        nextValues.offset += nextValues.length;
        int remaining = valueCount - position - 1;
        if (remaining <= 0)
        {
            throw new System.IO.EndOfStreamException();
        }

        count = Math.Min(remaining, count);
        if (nextValues.offset == nextValues.longs.Length)
        {
            long remainingBlocks = format.ByteCount(packedIntsVersion, remaining, bitsPerValue);
            int blocksToRead = (int)(Math.Min(remainingBlocks, nextBlocks.Length));
            @in.ReadBytes(nextBlocks, 0, blocksToRead);
            if (blocksToRead < nextBlocks.Length)
            {
                DummyArrays.Fill(nextBlocks, blocksToRead, nextBlocks.Length, (byte)(0));
            }

            bulkOperation.Decode(nextBlocks, 0, nextValues.longs, 0, iterations);
            nextValues.offset = 0;
        }

        nextValues.length = Math.Min(nextValues.longs.Length - nextValues.offset, count);
        position += nextValues.length;
        return nextValues;
    }

    public override int Ord()
    {
        return position;
    }
}