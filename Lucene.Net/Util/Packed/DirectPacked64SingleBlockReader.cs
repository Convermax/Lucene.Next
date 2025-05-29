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
internal sealed class DirectPacked64SingleBlockReader : PackedInts.ReaderImpl
{
    private readonly IndexInput @in;
    private readonly int bitsPerValue;
    private readonly long startPointer;
    private readonly int valuesPerBlock;
    private readonly long mask;
    internal DirectPacked64SingleBlockReader(int bitsPerValue, int valueCount, IndexInput @in) : base(valueCount)
    {
        this.@in = @in;
        this.bitsPerValue = bitsPerValue;
        startPointer = @in.GetFilePointer();
        valuesPerBlock = 64 / bitsPerValue;
        mask = ~(~0L << bitsPerValue);
    }

    public override long Get(int index)
    {
        int blockOffset = index / valuesPerBlock;
        long skip = ((long)(blockOffset)) << 3;
        try
        {
            @in.Seek(startPointer + skip);
            long block = @in.ReadLong();
            int offsetInBlock = index % valuesPerBlock;
            return (block >>> (offsetInBlock * bitsPerValue)) & mask;
        }
        catch (System.IO.IOException e)
        {
            throw new InvalidOperationException("failed", e);
        }
    }

    public long RamBytesUsed()
    {
        return 0;
    }
}