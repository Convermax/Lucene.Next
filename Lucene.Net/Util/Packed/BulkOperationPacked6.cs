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
internal sealed class BulkOperationPacked6 : BulkOperationPacked
{
    public BulkOperationPacked6() : base(6)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 58));
            values[valuesOffset++] = (int)(((block0 >>> 52) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 46) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 40) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 34) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 28) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 22) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 16) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 10) & 63L));
            values[valuesOffset++] = (int)(((block0 >>> 4) & 63L));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 15L) << 2) | (block1 >>> 62)));
            values[valuesOffset++] = (int)(((block1 >>> 56) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 50) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 44) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 38) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 32) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 26) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 20) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 14) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 8) & 63L));
            values[valuesOffset++] = (int)(((block1 >>> 2) & 63L));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 3L) << 4) | (block2 >>> 60)));
            values[valuesOffset++] = (int)(((block2 >>> 54) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 48) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 42) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 36) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 30) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 24) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 18) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 12) & 63L));
            values[valuesOffset++] = (int)(((block2 >>> 6) & 63L));
            values[valuesOffset++] = (int)((block2 & 63L));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = byte0 >>> 2;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte0 & 3) << 4) | (byte1 >>> 4);
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte1 & 15) << 2) | (byte2 >>> 6);
            values[valuesOffset++] = byte2 & 63;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 58;
            values[valuesOffset++] = (block0 >>> 52) & 63L;
            values[valuesOffset++] = (block0 >>> 46) & 63L;
            values[valuesOffset++] = (block0 >>> 40) & 63L;
            values[valuesOffset++] = (block0 >>> 34) & 63L;
            values[valuesOffset++] = (block0 >>> 28) & 63L;
            values[valuesOffset++] = (block0 >>> 22) & 63L;
            values[valuesOffset++] = (block0 >>> 16) & 63L;
            values[valuesOffset++] = (block0 >>> 10) & 63L;
            values[valuesOffset++] = (block0 >>> 4) & 63L;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 15L) << 2) | (block1 >>> 62);
            values[valuesOffset++] = (block1 >>> 56) & 63L;
            values[valuesOffset++] = (block1 >>> 50) & 63L;
            values[valuesOffset++] = (block1 >>> 44) & 63L;
            values[valuesOffset++] = (block1 >>> 38) & 63L;
            values[valuesOffset++] = (block1 >>> 32) & 63L;
            values[valuesOffset++] = (block1 >>> 26) & 63L;
            values[valuesOffset++] = (block1 >>> 20) & 63L;
            values[valuesOffset++] = (block1 >>> 14) & 63L;
            values[valuesOffset++] = (block1 >>> 8) & 63L;
            values[valuesOffset++] = (block1 >>> 2) & 63L;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 3L) << 4) | (block2 >>> 60);
            values[valuesOffset++] = (block2 >>> 54) & 63L;
            values[valuesOffset++] = (block2 >>> 48) & 63L;
            values[valuesOffset++] = (block2 >>> 42) & 63L;
            values[valuesOffset++] = (block2 >>> 36) & 63L;
            values[valuesOffset++] = (block2 >>> 30) & 63L;
            values[valuesOffset++] = (block2 >>> 24) & 63L;
            values[valuesOffset++] = (block2 >>> 18) & 63L;
            values[valuesOffset++] = (block2 >>> 12) & 63L;
            values[valuesOffset++] = (block2 >>> 6) & 63L;
            values[valuesOffset++] = block2 & 63L;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = byte0 >>> 2;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte0 & 3) << 4) | (byte1 >>> 4);
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte1 & 15) << 2) | (byte2 >>> 6);
            values[valuesOffset++] = byte2 & 63;
        }
    }
}