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
internal sealed class BulkOperationPacked17 : BulkOperationPacked
{
    public BulkOperationPacked17() : base(17)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 47));
            values[valuesOffset++] = (int)(((block0 >>> 30) & 131071));
            values[valuesOffset++] = (int)(((block0 >>> 13) & 131071));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 8191) << 4) | (block1 >>> 60)));
            values[valuesOffset++] = (int)(((block1 >>> 43) & 131071));
            values[valuesOffset++] = (int)(((block1 >>> 26) & 131071));
            values[valuesOffset++] = (int)(((block1 >>> 9) & 131071));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 511) << 8) | (block2 >>> 56)));
            values[valuesOffset++] = (int)(((block2 >>> 39) & 131071));
            values[valuesOffset++] = (int)(((block2 >>> 22) & 131071));
            values[valuesOffset++] = (int)(((block2 >>> 5) & 131071));
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block2 & 31) << 12) | (block3 >>> 52)));
            values[valuesOffset++] = (int)(((block3 >>> 35) & 131071));
            values[valuesOffset++] = (int)(((block3 >>> 18) & 131071));
            values[valuesOffset++] = (int)(((block3 >>> 1) & 131071));
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block3 & 1) << 16) | (block4 >>> 48)));
            values[valuesOffset++] = (int)(((block4 >>> 31) & 131071));
            values[valuesOffset++] = (int)(((block4 >>> 14) & 131071));
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block4 & 16383) << 3) | (block5 >>> 61)));
            values[valuesOffset++] = (int)(((block5 >>> 44) & 131071));
            values[valuesOffset++] = (int)(((block5 >>> 27) & 131071));
            values[valuesOffset++] = (int)(((block5 >>> 10) & 131071));
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block5 & 1023) << 7) | (block6 >>> 57)));
            values[valuesOffset++] = (int)(((block6 >>> 40) & 131071));
            values[valuesOffset++] = (int)(((block6 >>> 23) & 131071));
            values[valuesOffset++] = (int)(((block6 >>> 6) & 131071));
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block6 & 63) << 11) | (block7 >>> 53)));
            values[valuesOffset++] = (int)(((block7 >>> 36) & 131071));
            values[valuesOffset++] = (int)(((block7 >>> 19) & 131071));
            values[valuesOffset++] = (int)(((block7 >>> 2) & 131071));
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block7 & 3) << 15) | (block8 >>> 49)));
            values[valuesOffset++] = (int)(((block8 >>> 32) & 131071));
            values[valuesOffset++] = (int)(((block8 >>> 15) & 131071));
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block8 & 32767) << 2) | (block9 >>> 62)));
            values[valuesOffset++] = (int)(((block9 >>> 45) & 131071));
            values[valuesOffset++] = (int)(((block9 >>> 28) & 131071));
            values[valuesOffset++] = (int)(((block9 >>> 11) & 131071));
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block9 & 2047) << 6) | (block10 >>> 58)));
            values[valuesOffset++] = (int)(((block10 >>> 41) & 131071));
            values[valuesOffset++] = (int)(((block10 >>> 24) & 131071));
            values[valuesOffset++] = (int)(((block10 >>> 7) & 131071));
            long block11 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block10 & 127) << 10) | (block11 >>> 54)));
            values[valuesOffset++] = (int)(((block11 >>> 37) & 131071));
            values[valuesOffset++] = (int)(((block11 >>> 20) & 131071));
            values[valuesOffset++] = (int)(((block11 >>> 3) & 131071));
            long block12 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block11 & 7) << 14) | (block12 >>> 50)));
            values[valuesOffset++] = (int)(((block12 >>> 33) & 131071));
            values[valuesOffset++] = (int)(((block12 >>> 16) & 131071));
            long block13 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block12 & 65535) << 1) | (block13 >>> 63)));
            values[valuesOffset++] = (int)(((block13 >>> 46) & 131071));
            values[valuesOffset++] = (int)(((block13 >>> 29) & 131071));
            values[valuesOffset++] = (int)(((block13 >>> 12) & 131071));
            long block14 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block13 & 4095) << 5) | (block14 >>> 59)));
            values[valuesOffset++] = (int)(((block14 >>> 42) & 131071));
            values[valuesOffset++] = (int)(((block14 >>> 25) & 131071));
            values[valuesOffset++] = (int)(((block14 >>> 8) & 131071));
            long block15 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block14 & 255) << 9) | (block15 >>> 55)));
            values[valuesOffset++] = (int)(((block15 >>> 38) & 131071));
            values[valuesOffset++] = (int)(((block15 >>> 21) & 131071));
            values[valuesOffset++] = (int)(((block15 >>> 4) & 131071));
            long block16 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block15 & 15) << 13) | (block16 >>> 51)));
            values[valuesOffset++] = (int)(((block16 >>> 34) & 131071));
            values[valuesOffset++] = (int)(((block16 >>> 17) & 131071));
            values[valuesOffset++] = (int)((block16 & 131071));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 9) | (byte1 << 1) | (byte2 >>> 7);
            int byte3 = blocks[blocksOffset++] & 0xFF;
            int byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 127) << 10) | (byte3 << 2) | (byte4 >>> 6);
            int byte5 = blocks[blocksOffset++] & 0xFF;
            int byte6 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 63) << 11) | (byte5 << 3) | (byte6 >>> 5);
            int byte7 = blocks[blocksOffset++] & 0xFF;
            int byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte6 & 31) << 12) | (byte7 << 4) | (byte8 >>> 4);
            int byte9 = blocks[blocksOffset++] & 0xFF;
            int byte10 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte8 & 15) << 13) | (byte9 << 5) | (byte10 >>> 3);
            int byte11 = blocks[blocksOffset++] & 0xFF;
            int byte12 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte10 & 7) << 14) | (byte11 << 6) | (byte12 >>> 2);
            int byte13 = blocks[blocksOffset++] & 0xFF;
            int byte14 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte12 & 3) << 15) | (byte13 << 7) | (byte14 >>> 1);
            int byte15 = blocks[blocksOffset++] & 0xFF;
            int byte16 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte14 & 1) << 16) | (byte15 << 8) | byte16;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 47;
            values[valuesOffset++] = (block0 >>> 30) & 131071;
            values[valuesOffset++] = (block0 >>> 13) & 131071;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 8191) << 4) | (block1 >>> 60);
            values[valuesOffset++] = (block1 >>> 43) & 131071;
            values[valuesOffset++] = (block1 >>> 26) & 131071;
            values[valuesOffset++] = (block1 >>> 9) & 131071;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 511) << 8) | (block2 >>> 56);
            values[valuesOffset++] = (block2 >>> 39) & 131071;
            values[valuesOffset++] = (block2 >>> 22) & 131071;
            values[valuesOffset++] = (block2 >>> 5) & 131071;
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block2 & 31) << 12) | (block3 >>> 52);
            values[valuesOffset++] = (block3 >>> 35) & 131071;
            values[valuesOffset++] = (block3 >>> 18) & 131071;
            values[valuesOffset++] = (block3 >>> 1) & 131071;
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block3 & 1) << 16) | (block4 >>> 48);
            values[valuesOffset++] = (block4 >>> 31) & 131071;
            values[valuesOffset++] = (block4 >>> 14) & 131071;
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block4 & 16383) << 3) | (block5 >>> 61);
            values[valuesOffset++] = (block5 >>> 44) & 131071;
            values[valuesOffset++] = (block5 >>> 27) & 131071;
            values[valuesOffset++] = (block5 >>> 10) & 131071;
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block5 & 1023) << 7) | (block6 >>> 57);
            values[valuesOffset++] = (block6 >>> 40) & 131071;
            values[valuesOffset++] = (block6 >>> 23) & 131071;
            values[valuesOffset++] = (block6 >>> 6) & 131071;
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block6 & 63) << 11) | (block7 >>> 53);
            values[valuesOffset++] = (block7 >>> 36) & 131071;
            values[valuesOffset++] = (block7 >>> 19) & 131071;
            values[valuesOffset++] = (block7 >>> 2) & 131071;
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block7 & 3) << 15) | (block8 >>> 49);
            values[valuesOffset++] = (block8 >>> 32) & 131071;
            values[valuesOffset++] = (block8 >>> 15) & 131071;
            long block9 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block8 & 32767) << 2) | (block9 >>> 62);
            values[valuesOffset++] = (block9 >>> 45) & 131071;
            values[valuesOffset++] = (block9 >>> 28) & 131071;
            values[valuesOffset++] = (block9 >>> 11) & 131071;
            long block10 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block9 & 2047) << 6) | (block10 >>> 58);
            values[valuesOffset++] = (block10 >>> 41) & 131071;
            values[valuesOffset++] = (block10 >>> 24) & 131071;
            values[valuesOffset++] = (block10 >>> 7) & 131071;
            long block11 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block10 & 127) << 10) | (block11 >>> 54);
            values[valuesOffset++] = (block11 >>> 37) & 131071;
            values[valuesOffset++] = (block11 >>> 20) & 131071;
            values[valuesOffset++] = (block11 >>> 3) & 131071;
            long block12 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block11 & 7) << 14) | (block12 >>> 50);
            values[valuesOffset++] = (block12 >>> 33) & 131071;
            values[valuesOffset++] = (block12 >>> 16) & 131071;
            long block13 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block12 & 65535) << 1) | (block13 >>> 63);
            values[valuesOffset++] = (block13 >>> 46) & 131071;
            values[valuesOffset++] = (block13 >>> 29) & 131071;
            values[valuesOffset++] = (block13 >>> 12) & 131071;
            long block14 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block13 & 4095) << 5) | (block14 >>> 59);
            values[valuesOffset++] = (block14 >>> 42) & 131071;
            values[valuesOffset++] = (block14 >>> 25) & 131071;
            values[valuesOffset++] = (block14 >>> 8) & 131071;
            long block15 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block14 & 255) << 9) | (block15 >>> 55);
            values[valuesOffset++] = (block15 >>> 38) & 131071;
            values[valuesOffset++] = (block15 >>> 21) & 131071;
            values[valuesOffset++] = (block15 >>> 4) & 131071;
            long block16 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block15 & 15) << 13) | (block16 >>> 51);
            values[valuesOffset++] = (block16 >>> 34) & 131071;
            values[valuesOffset++] = (block16 >>> 17) & 131071;
            values[valuesOffset++] = block16 & 131071;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 9) | (byte1 << 1) | (byte2 >>> 7);
            long byte3 = blocks[blocksOffset++] & 0xFF;
            long byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 127) << 10) | (byte3 << 2) | (byte4 >>> 6);
            long byte5 = blocks[blocksOffset++] & 0xFF;
            long byte6 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 63) << 11) | (byte5 << 3) | (byte6 >>> 5);
            long byte7 = blocks[blocksOffset++] & 0xFF;
            long byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte6 & 31) << 12) | (byte7 << 4) | (byte8 >>> 4);
            long byte9 = blocks[blocksOffset++] & 0xFF;
            long byte10 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte8 & 15) << 13) | (byte9 << 5) | (byte10 >>> 3);
            long byte11 = blocks[blocksOffset++] & 0xFF;
            long byte12 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte10 & 7) << 14) | (byte11 << 6) | (byte12 >>> 2);
            long byte13 = blocks[blocksOffset++] & 0xFF;
            long byte14 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte12 & 3) << 15) | (byte13 << 7) | (byte14 >>> 1);
            long byte15 = blocks[blocksOffset++] & 0xFF;
            long byte16 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte14 & 1) << 16) | (byte15 << 8) | byte16;
        }
    }
}