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
internal sealed class BulkOperationPacked20 : BulkOperationPacked
{
    public BulkOperationPacked20() : base(20)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 44));
            values[valuesOffset++] = (int)(((block0 >>> 24) & 1048575L));
            values[valuesOffset++] = (int)(((block0 >>> 4) & 1048575L));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 15L) << 16) | (block1 >>> 48)));
            values[valuesOffset++] = (int)(((block1 >>> 28) & 1048575L));
            values[valuesOffset++] = (int)(((block1 >>> 8) & 1048575L));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 255L) << 12) | (block2 >>> 52)));
            values[valuesOffset++] = (int)(((block2 >>> 32) & 1048575L));
            values[valuesOffset++] = (int)(((block2 >>> 12) & 1048575L));
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block2 & 4095L) << 8) | (block3 >>> 56)));
            values[valuesOffset++] = (int)(((block3 >>> 36) & 1048575L));
            values[valuesOffset++] = (int)(((block3 >>> 16) & 1048575L));
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block3 & 65535L) << 4) | (block4 >>> 60)));
            values[valuesOffset++] = (int)(((block4 >>> 40) & 1048575L));
            values[valuesOffset++] = (int)(((block4 >>> 20) & 1048575L));
            values[valuesOffset++] = (int)((block4 & 1048575L));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 12) | (byte1 << 4) | (byte2 >>> 4);
            int byte3 = blocks[blocksOffset++] & 0xFF;
            int byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 15) << 16) | (byte3 << 8) | byte4;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 44;
            values[valuesOffset++] = (block0 >>> 24) & 1048575L;
            values[valuesOffset++] = (block0 >>> 4) & 1048575L;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 15L) << 16) | (block1 >>> 48);
            values[valuesOffset++] = (block1 >>> 28) & 1048575L;
            values[valuesOffset++] = (block1 >>> 8) & 1048575L;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 255L) << 12) | (block2 >>> 52);
            values[valuesOffset++] = (block2 >>> 32) & 1048575L;
            values[valuesOffset++] = (block2 >>> 12) & 1048575L;
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block2 & 4095L) << 8) | (block3 >>> 56);
            values[valuesOffset++] = (block3 >>> 36) & 1048575L;
            values[valuesOffset++] = (block3 >>> 16) & 1048575L;
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block3 & 65535L) << 4) | (block4 >>> 60);
            values[valuesOffset++] = (block4 >>> 40) & 1048575L;
            values[valuesOffset++] = (block4 >>> 20) & 1048575L;
            values[valuesOffset++] = block4 & 1048575L;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 12) | (byte1 << 4) | (byte2 >>> 4);
            long byte3 = blocks[blocksOffset++] & 0xFF;
            long byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 15) << 16) | (byte3 << 8) | byte4;
        }
    }
}