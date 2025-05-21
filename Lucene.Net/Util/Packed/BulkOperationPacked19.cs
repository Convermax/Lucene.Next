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
internal sealed class BulkOperationPacked19 : BulkOperationPacked
{
    public BulkOperationPacked19() : base(19)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 45));
            values[valuesOffset++] = (int)(((block0 >>> 26) & 524287));
            values[valuesOffset++] = (int)(((block0 >>> 7) & 524287));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 127) << 12) | (block1 >>> 52)));
            values[valuesOffset++] = (int)(((block1 >>> 33) & 524287));
            values[valuesOffset++] = (int)(((block1 >>> 14) & 524287));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 16383) << 5) | (block2 >>> 59)));
            values[valuesOffset++] = (int)(((block2 >>> 40) & 524287));
            values[valuesOffset++] = (int)(((block2 >>> 21) & 524287));
            values[valuesOffset++] = (int)(((block2 >>> 2) & 524287));
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block2 & 3) << 17) | (block3 >>> 47)));
            values[valuesOffset++] = (int)(((block3 >>> 28) & 524287));
            values[valuesOffset++] = (int)(((block3 >>> 9) & 524287));
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block3 & 511) << 10) | (block4 >>> 54)));
            values[valuesOffset++] = (int)(((block4 >>> 35) & 524287));
            values[valuesOffset++] = (int)(((block4 >>> 16) & 524287));
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block4 & 65535) << 3) | (block5 >>> 61)));
            values[valuesOffset++] = (int)(((block5 >>> 42) & 524287));
            values[valuesOffset++] = (int)(((block5 >>> 23) & 524287));
            values[valuesOffset++] = (int)(((block5 >>> 4) & 524287));
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block5 & 15) << 15) | (block6 >>> 49)));
            values[valuesOffset++] = (int)(((block6 >>> 30) & 524287));
            values[valuesOffset++] = (int)(((block6 >>> 11) & 524287));
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block6 & 2047) << 8) | (block7 >>> 56)));
            values[valuesOffset++] = (int)(((block7 >>> 37) & 524287));
            values[valuesOffset++] = (int)(((block7 >>> 18) & 524287));
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block7 & 262143) << 1) | (block8 >>> 63)));
            values[valuesOffset++] = (int)(((block8 >>> 44) & 524287));
            values[valuesOffset++] = (int)(((block8 >>> 25) & 524287));
            values[valuesOffset++] = (int)(((block8 >>> 6) & 524287));
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block8 & 63) << 13) | (block9 >>> 51)));
            values[valuesOffset++] = (int)(((block9 >>> 32) & 524287));
            values[valuesOffset++] = (int)(((block9 >>> 13) & 524287));
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block9 & 8191) << 6) | (block10 >>> 58)));
            values[valuesOffset++] = (int)(((block10 >>> 39) & 524287));
            values[valuesOffset++] = (int)(((block10 >>> 20) & 524287));
            values[valuesOffset++] = (int)(((block10 >>> 1) & 524287));
            long block11 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block10 & 1) << 18) | (block11 >>> 46)));
            values[valuesOffset++] = (int)(((block11 >>> 27) & 524287));
            values[valuesOffset++] = (int)(((block11 >>> 8) & 524287));
            long block12 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block11 & 255) << 11) | (block12 >>> 53)));
            values[valuesOffset++] = (int)(((block12 >>> 34) & 524287));
            values[valuesOffset++] = (int)(((block12 >>> 15) & 524287));
            long block13 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block12 & 32767) << 4) | (block13 >>> 60)));
            values[valuesOffset++] = (int)(((block13 >>> 41) & 524287));
            values[valuesOffset++] = (int)(((block13 >>> 22) & 524287));
            values[valuesOffset++] = (int)(((block13 >>> 3) & 524287));
            long block14 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block13 & 7) << 16) | (block14 >>> 48)));
            values[valuesOffset++] = (int)(((block14 >>> 29) & 524287));
            values[valuesOffset++] = (int)(((block14 >>> 10) & 524287));
            long block15 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block14 & 1023) << 9) | (block15 >>> 55)));
            values[valuesOffset++] = (int)(((block15 >>> 36) & 524287));
            values[valuesOffset++] = (int)(((block15 >>> 17) & 524287));
            long block16 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block15 & 131071) << 2) | (block16 >>> 62)));
            values[valuesOffset++] = (int)(((block16 >>> 43) & 524287));
            values[valuesOffset++] = (int)(((block16 >>> 24) & 524287));
            values[valuesOffset++] = (int)(((block16 >>> 5) & 524287));
            long block17 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block16 & 31) << 14) | (block17 >>> 50)));
            values[valuesOffset++] = (int)(((block17 >>> 31) & 524287));
            values[valuesOffset++] = (int)(((block17 >>> 12) & 524287));
            long block18 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block17 & 4095) << 7) | (block18 >>> 57)));
            values[valuesOffset++] = (int)(((block18 >>> 38) & 524287));
            values[valuesOffset++] = (int)(((block18 >>> 19) & 524287));
            values[valuesOffset++] = (int)((block18 & 524287));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 11) | (byte1 << 3) | (byte2 >>> 5);
            int byte3 = blocks[blocksOffset++] & 0xFF;
            int byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 31) << 14) | (byte3 << 6) | (byte4 >>> 2);
            int byte5 = blocks[blocksOffset++] & 0xFF;
            int byte6 = blocks[blocksOffset++] & 0xFF;
            int byte7 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 3) << 17) | (byte5 << 9) | (byte6 << 1) | (byte7 >>> 7);
            int byte8 = blocks[blocksOffset++] & 0xFF;
            int byte9 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte7 & 127) << 12) | (byte8 << 4) | (byte9 >>> 4);
            int byte10 = blocks[blocksOffset++] & 0xFF;
            int byte11 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte9 & 15) << 15) | (byte10 << 7) | (byte11 >>> 1);
            int byte12 = blocks[blocksOffset++] & 0xFF;
            int byte13 = blocks[blocksOffset++] & 0xFF;
            int byte14 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte11 & 1) << 18) | (byte12 << 10) | (byte13 << 2) | (byte14 >>> 6);
            int byte15 = blocks[blocksOffset++] & 0xFF;
            int byte16 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte14 & 63) << 13) | (byte15 << 5) | (byte16 >>> 3);
            int byte17 = blocks[blocksOffset++] & 0xFF;
            int byte18 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte16 & 7) << 16) | (byte17 << 8) | byte18;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 45;
            values[valuesOffset++] = (block0 >>> 26) & 524287;
            values[valuesOffset++] = (block0 >>> 7) & 524287;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 127) << 12) | (block1 >>> 52);
            values[valuesOffset++] = (block1 >>> 33) & 524287;
            values[valuesOffset++] = (block1 >>> 14) & 524287;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 16383) << 5) | (block2 >>> 59);
            values[valuesOffset++] = (block2 >>> 40) & 524287;
            values[valuesOffset++] = (block2 >>> 21) & 524287;
            values[valuesOffset++] = (block2 >>> 2) & 524287;
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block2 & 3) << 17) | (block3 >>> 47);
            values[valuesOffset++] = (block3 >>> 28) & 524287;
            values[valuesOffset++] = (block3 >>> 9) & 524287;
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block3 & 511) << 10) | (block4 >>> 54);
            values[valuesOffset++] = (block4 >>> 35) & 524287;
            values[valuesOffset++] = (block4 >>> 16) & 524287;
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block4 & 65535) << 3) | (block5 >>> 61);
            values[valuesOffset++] = (block5 >>> 42) & 524287;
            values[valuesOffset++] = (block5 >>> 23) & 524287;
            values[valuesOffset++] = (block5 >>> 4) & 524287;
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block5 & 15) << 15) | (block6 >>> 49);
            values[valuesOffset++] = (block6 >>> 30) & 524287;
            values[valuesOffset++] = (block6 >>> 11) & 524287;
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block6 & 2047) << 8) | (block7 >>> 56);
            values[valuesOffset++] = (block7 >>> 37) & 524287;
            values[valuesOffset++] = (block7 >>> 18) & 524287;
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block7 & 262143) << 1) | (block8 >>> 63);
            values[valuesOffset++] = (block8 >>> 44) & 524287;
            values[valuesOffset++] = (block8 >>> 25) & 524287;
            values[valuesOffset++] = (block8 >>> 6) & 524287;
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block8 & 63) << 13) | (block9 >>> 51);
            values[valuesOffset++] = (block9 >>> 32) & 524287;
            values[valuesOffset++] = (block9 >>> 13) & 524287;
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block9 & 8191) << 6) | (block10 >>> 58);
            values[valuesOffset++] = (block10 >>> 39) & 524287;
            values[valuesOffset++] = (block10 >>> 20) & 524287;
            values[valuesOffset++] = (block10 >>> 1) & 524287;
            long block11 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block10 & 1) << 18) | (block11 >>> 46);
            values[valuesOffset++] = (block11 >>> 27) & 524287;
            values[valuesOffset++] = (block11 >>> 8) & 524287;
            long block12 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block11 & 255) << 11) | (block12 >>> 53);
            values[valuesOffset++] = (block12 >>> 34) & 524287;
            values[valuesOffset++] = (block12 >>> 15) & 524287;
            long block13 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block12 & 32767) << 4) | (block13 >>> 60);
            values[valuesOffset++] = (block13 >>> 41) & 524287;
            values[valuesOffset++] = (block13 >>> 22) & 524287;
            values[valuesOffset++] = (block13 >>> 3) & 524287;
            long block14 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block13 & 7) << 16) | (block14 >>> 48);
            values[valuesOffset++] = (block14 >>> 29) & 524287;
            values[valuesOffset++] = (block14 >>> 10) & 524287;
            long block15 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block14 & 1023) << 9) | (block15 >>> 55);
            values[valuesOffset++] = (block15 >>> 36) & 524287;
            values[valuesOffset++] = (block15 >>> 17) & 524287;
            long block16 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block15 & 131071) << 2) | (block16 >>> 62);
            values[valuesOffset++] = (block16 >>> 43) & 524287;
            values[valuesOffset++] = (block16 >>> 24) & 524287;
            values[valuesOffset++] = (block16 >>> 5) & 524287;
            long block17 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block16 & 31) << 14) | (block17 >>> 50);
            values[valuesOffset++] = (block17 >>> 31) & 524287;
            values[valuesOffset++] = (block17 >>> 12) & 524287;
            long block18 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block17 & 4095) << 7) | (block18 >>> 57);
            values[valuesOffset++] = (block18 >>> 38) & 524287;
            values[valuesOffset++] = (block18 >>> 19) & 524287;
            values[valuesOffset++] = block18 & 524287;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 11) | (byte1 << 3) | (byte2 >>> 5);
            long byte3 = blocks[blocksOffset++] & 0xFF;
            long byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 31) << 14) | (byte3 << 6) | (byte4 >>> 2);
            long byte5 = blocks[blocksOffset++] & 0xFF;
            long byte6 = blocks[blocksOffset++] & 0xFF;
            long byte7 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 3) << 17) | (byte5 << 9) | (byte6 << 1) | (byte7 >>> 7);
            long byte8 = blocks[blocksOffset++] & 0xFF;
            long byte9 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte7 & 127) << 12) | (byte8 << 4) | (byte9 >>> 4);
            long byte10 = blocks[blocksOffset++] & 0xFF;
            long byte11 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte9 & 15) << 15) | (byte10 << 7) | (byte11 >>> 1);
            long byte12 = blocks[blocksOffset++] & 0xFF;
            long byte13 = blocks[blocksOffset++] & 0xFF;
            long byte14 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte11 & 1) << 18) | (byte12 << 10) | (byte13 << 2) | (byte14 >>> 6);
            long byte15 = blocks[blocksOffset++] & 0xFF;
            long byte16 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte14 & 63) << 13) | (byte15 << 5) | (byte16 >>> 3);
            long byte17 = blocks[blocksOffset++] & 0xFF;
            long byte18 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte16 & 7) << 16) | (byte17 << 8) | byte18;
        }
    }
}