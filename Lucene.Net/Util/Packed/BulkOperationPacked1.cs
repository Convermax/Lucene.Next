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
internal sealed class BulkOperationPacked1 : BulkOperationPacked
{
    public BulkOperationPacked1() : base(1)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 63; shift >= 0; shift -= 1)
            {
                values[valuesOffset++] = (int)(((block >>> shift) & 1));
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 7) & 1;
            values[valuesOffset++] = (block >>> 6) & 1;
            values[valuesOffset++] = (block >>> 5) & 1;
            values[valuesOffset++] = (block >>> 4) & 1;
            values[valuesOffset++] = (block >>> 3) & 1;
            values[valuesOffset++] = (block >>> 2) & 1;
            values[valuesOffset++] = (block >>> 1) & 1;
            values[valuesOffset++] = block & 1;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block = blocks[blocksOffset++];
            for (int shift = 63; shift >= 0; shift -= 1)
            {
                values[valuesOffset++] = (block >>> shift) & 1;
            }
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int j = 0; j < iterations; ++j)
        {
            byte block = blocks[blocksOffset++];
            values[valuesOffset++] = (block >>> 7) & 1;
            values[valuesOffset++] = (block >>> 6) & 1;
            values[valuesOffset++] = (block >>> 5) & 1;
            values[valuesOffset++] = (block >>> 4) & 1;
            values[valuesOffset++] = (block >>> 3) & 1;
            values[valuesOffset++] = (block >>> 2) & 1;
            values[valuesOffset++] = (block >>> 1) & 1;
            values[valuesOffset++] = block & 1;
        }
    }
}