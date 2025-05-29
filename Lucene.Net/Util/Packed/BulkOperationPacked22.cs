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
internal sealed class BulkOperationPacked22 : BulkOperationPacked
{
    public BulkOperationPacked22() : base(22)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 42));
            values[valuesOffset++] = (int)(((block0 >>> 20) & 4194303L));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 1048575L) << 2) | (block1 >>> 62)));
            values[valuesOffset++] = (int)(((block1 >>> 40) & 4194303L));
            values[valuesOffset++] = (int)(((block1 >>> 18) & 4194303L));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 262143L) << 4) | (block2 >>> 60)));
            values[valuesOffset++] = (int)(((block2 >>> 38) & 4194303L));
            values[valuesOffset++] = (int)(((block2 >>> 16) & 4194303L));
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block2 & 65535L) << 6) | (block3 >>> 58)));
            values[valuesOffset++] = (int)(((block3 >>> 36) & 4194303L));
            values[valuesOffset++] = (int)(((block3 >>> 14) & 4194303L));
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block3 & 16383L) << 8) | (block4 >>> 56)));
            values[valuesOffset++] = (int)(((block4 >>> 34) & 4194303L));
            values[valuesOffset++] = (int)(((block4 >>> 12) & 4194303L));
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block4 & 4095L) << 10) | (block5 >>> 54)));
            values[valuesOffset++] = (int)(((block5 >>> 32) & 4194303L));
            values[valuesOffset++] = (int)(((block5 >>> 10) & 4194303L));
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block5 & 1023L) << 12) | (block6 >>> 52)));
            values[valuesOffset++] = (int)(((block6 >>> 30) & 4194303L));
            values[valuesOffset++] = (int)(((block6 >>> 8) & 4194303L));
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block6 & 255L) << 14) | (block7 >>> 50)));
            values[valuesOffset++] = (int)(((block7 >>> 28) & 4194303L));
            values[valuesOffset++] = (int)(((block7 >>> 6) & 4194303L));
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block7 & 63L) << 16) | (block8 >>> 48)));
            values[valuesOffset++] = (int)(((block8 >>> 26) & 4194303L));
            values[valuesOffset++] = (int)(((block8 >>> 4) & 4194303L));
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block8 & 15L) << 18) | (block9 >>> 46)));
            values[valuesOffset++] = (int)(((block9 >>> 24) & 4194303L));
            values[valuesOffset++] = (int)(((block9 >>> 2) & 4194303L));
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block9 & 3L) << 20) | (block10 >>> 44)));
            values[valuesOffset++] = (int)(((block10 >>> 22) & 4194303L));
            values[valuesOffset++] = (int)((block10 & 4194303L));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 14) | (byte1 << 6) | (byte2 >>> 2);
            int byte3 = blocks[blocksOffset++] & 0xFF;
            int byte4 = blocks[blocksOffset++] & 0xFF;
            int byte5 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 3) << 20) | (byte3 << 12) | (byte4 << 4) | (byte5 >>> 4);
            int byte6 = blocks[blocksOffset++] & 0xFF;
            int byte7 = blocks[blocksOffset++] & 0xFF;
            int byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte5 & 15) << 18) | (byte6 << 10) | (byte7 << 2) | (byte8 >>> 6);
            int byte9 = blocks[blocksOffset++] & 0xFF;
            int byte10 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte8 & 63) << 16) | (byte9 << 8) | byte10;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 42;
            values[valuesOffset++] = (block0 >>> 20) & 4194303L;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 1048575L) << 2) | (block1 >>> 62);
            values[valuesOffset++] = (block1 >>> 40) & 4194303L;
            values[valuesOffset++] = (block1 >>> 18) & 4194303L;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 262143L) << 4) | (block2 >>> 60);
            values[valuesOffset++] = (block2 >>> 38) & 4194303L;
            values[valuesOffset++] = (block2 >>> 16) & 4194303L;
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block2 & 65535L) << 6) | (block3 >>> 58);
            values[valuesOffset++] = (block3 >>> 36) & 4194303L;
            values[valuesOffset++] = (block3 >>> 14) & 4194303L;
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block3 & 16383L) << 8) | (block4 >>> 56);
            values[valuesOffset++] = (block4 >>> 34) & 4194303L;
            values[valuesOffset++] = (block4 >>> 12) & 4194303L;
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block4 & 4095L) << 10) | (block5 >>> 54);
            values[valuesOffset++] = (block5 >>> 32) & 4194303L;
            values[valuesOffset++] = (block5 >>> 10) & 4194303L;
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block5 & 1023L) << 12) | (block6 >>> 52);
            values[valuesOffset++] = (block6 >>> 30) & 4194303L;
            values[valuesOffset++] = (block6 >>> 8) & 4194303L;
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block6 & 255L) << 14) | (block7 >>> 50);
            values[valuesOffset++] = (block7 >>> 28) & 4194303L;
            values[valuesOffset++] = (block7 >>> 6) & 4194303L;
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block7 & 63L) << 16) | (block8 >>> 48);
            values[valuesOffset++] = (block8 >>> 26) & 4194303L;
            values[valuesOffset++] = (block8 >>> 4) & 4194303L;
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block8 & 15L) << 18) | (block9 >>> 46);
            values[valuesOffset++] = (block9 >>> 24) & 4194303L;
            values[valuesOffset++] = (block9 >>> 2) & 4194303L;
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block9 & 3L) << 20) | (block10 >>> 44);
            values[valuesOffset++] = (block10 >>> 22) & 4194303L;
            values[valuesOffset++] = block10 & 4194303L;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 14) | (byte1 << 6) | (byte2 >>> 2);
            long byte3 = blocks[blocksOffset++] & 0xFF;
            long byte4 = blocks[blocksOffset++] & 0xFF;
            long byte5 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 3) << 20) | (byte3 << 12) | (byte4 << 4) | (byte5 >>> 4);
            long byte6 = blocks[blocksOffset++] & 0xFF;
            long byte7 = blocks[blocksOffset++] & 0xFF;
            long byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte5 & 15) << 18) | (byte6 << 10) | (byte7 << 2) | (byte8 >>> 6);
            long byte9 = blocks[blocksOffset++] & 0xFF;
            long byte10 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte8 & 63) << 16) | (byte9 << 8) | byte10;
        }
    }
}