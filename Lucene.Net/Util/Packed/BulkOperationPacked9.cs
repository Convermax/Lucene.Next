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
internal sealed class BulkOperationPacked9 : BulkOperationPacked
{
    public BulkOperationPacked9() : base(9)
    {
    }

    public override void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((block0 >>> 55));
            values[valuesOffset++] = (int)(((block0 >>> 46) & 511));
            values[valuesOffset++] = (int)(((block0 >>> 37) & 511));
            values[valuesOffset++] = (int)(((block0 >>> 28) & 511));
            values[valuesOffset++] = (int)(((block0 >>> 19) & 511));
            values[valuesOffset++] = (int)(((block0 >>> 10) & 511));
            values[valuesOffset++] = (int)(((block0 >>> 1) & 511));
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block0 & 1) << 8) | (block1 >>> 56)));
            values[valuesOffset++] = (int)(((block1 >>> 47) & 511));
            values[valuesOffset++] = (int)(((block1 >>> 38) & 511));
            values[valuesOffset++] = (int)(((block1 >>> 29) & 511));
            values[valuesOffset++] = (int)(((block1 >>> 20) & 511));
            values[valuesOffset++] = (int)(((block1 >>> 11) & 511));
            values[valuesOffset++] = (int)(((block1 >>> 2) & 511));
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block1 & 3) << 7) | (block2 >>> 57)));
            values[valuesOffset++] = (int)(((block2 >>> 48) & 511));
            values[valuesOffset++] = (int)(((block2 >>> 39) & 511));
            values[valuesOffset++] = (int)(((block2 >>> 30) & 511));
            values[valuesOffset++] = (int)(((block2 >>> 21) & 511));
            values[valuesOffset++] = (int)(((block2 >>> 12) & 511));
            values[valuesOffset++] = (int)(((block2 >>> 3) & 511));
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block2 & 7) << 6) | (block3 >>> 58)));
            values[valuesOffset++] = (int)(((block3 >>> 49) & 511));
            values[valuesOffset++] = (int)(((block3 >>> 40) & 511));
            values[valuesOffset++] = (int)(((block3 >>> 31) & 511));
            values[valuesOffset++] = (int)(((block3 >>> 22) & 511));
            values[valuesOffset++] = (int)(((block3 >>> 13) & 511));
            values[valuesOffset++] = (int)(((block3 >>> 4) & 511));
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block3 & 15) << 5) | (block4 >>> 59)));
            values[valuesOffset++] = (int)(((block4 >>> 50) & 511));
            values[valuesOffset++] = (int)(((block4 >>> 41) & 511));
            values[valuesOffset++] = (int)(((block4 >>> 32) & 511));
            values[valuesOffset++] = (int)(((block4 >>> 23) & 511));
            values[valuesOffset++] = (int)(((block4 >>> 14) & 511));
            values[valuesOffset++] = (int)(((block4 >>> 5) & 511));
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block4 & 31) << 4) | (block5 >>> 60)));
            values[valuesOffset++] = (int)(((block5 >>> 51) & 511));
            values[valuesOffset++] = (int)(((block5 >>> 42) & 511));
            values[valuesOffset++] = (int)(((block5 >>> 33) & 511));
            values[valuesOffset++] = (int)(((block5 >>> 24) & 511));
            values[valuesOffset++] = (int)(((block5 >>> 15) & 511));
            values[valuesOffset++] = (int)(((block5 >>> 6) & 511));
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block5 & 63) << 3) | (block6 >>> 61)));
            values[valuesOffset++] = (int)(((block6 >>> 52) & 511));
            values[valuesOffset++] = (int)(((block6 >>> 43) & 511));
            values[valuesOffset++] = (int)(((block6 >>> 34) & 511));
            values[valuesOffset++] = (int)(((block6 >>> 25) & 511));
            values[valuesOffset++] = (int)(((block6 >>> 16) & 511));
            values[valuesOffset++] = (int)(((block6 >>> 7) & 511));
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block6 & 127) << 2) | (block7 >>> 62)));
            values[valuesOffset++] = (int)(((block7 >>> 53) & 511));
            values[valuesOffset++] = (int)(((block7 >>> 44) & 511));
            values[valuesOffset++] = (int)(((block7 >>> 35) & 511));
            values[valuesOffset++] = (int)(((block7 >>> 26) & 511));
            values[valuesOffset++] = (int)(((block7 >>> 17) & 511));
            values[valuesOffset++] = (int)(((block7 >>> 8) & 511));
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = (int)((((block7 & 255) << 1) | (block8 >>> 63)));
            values[valuesOffset++] = (int)(((block8 >>> 54) & 511));
            values[valuesOffset++] = (int)(((block8 >>> 45) & 511));
            values[valuesOffset++] = (int)(((block8 >>> 36) & 511));
            values[valuesOffset++] = (int)(((block8 >>> 27) & 511));
            values[valuesOffset++] = (int)(((block8 >>> 18) & 511));
            values[valuesOffset++] = (int)(((block8 >>> 9) & 511));
            values[valuesOffset++] = (int)((block8 & 511));
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            int byte0 = blocks[blocksOffset++] & 0xFF;
            int byte1 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 1) | (byte1 >>> 7);
            int byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte1 & 127) << 2) | (byte2 >>> 6);
            int byte3 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 63) << 3) | (byte3 >>> 5);
            int byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte3 & 31) << 4) | (byte4 >>> 4);
            int byte5 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 15) << 5) | (byte5 >>> 3);
            int byte6 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte5 & 7) << 6) | (byte6 >>> 2);
            int byte7 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte6 & 3) << 7) | (byte7 >>> 1);
            int byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte7 & 1) << 8) | byte8;
        }
    }

    public override void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long block0 = blocks[blocksOffset++];
            values[valuesOffset++] = block0 >>> 55;
            values[valuesOffset++] = (block0 >>> 46) & 511;
            values[valuesOffset++] = (block0 >>> 37) & 511;
            values[valuesOffset++] = (block0 >>> 28) & 511;
            values[valuesOffset++] = (block0 >>> 19) & 511;
            values[valuesOffset++] = (block0 >>> 10) & 511;
            values[valuesOffset++] = (block0 >>> 1) & 511;
            long block1 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block0 & 1) << 8) | (block1 >>> 56);
            values[valuesOffset++] = (block1 >>> 47) & 511;
            values[valuesOffset++] = (block1 >>> 38) & 511;
            values[valuesOffset++] = (block1 >>> 29) & 511;
            values[valuesOffset++] = (block1 >>> 20) & 511;
            values[valuesOffset++] = (block1 >>> 11) & 511;
            values[valuesOffset++] = (block1 >>> 2) & 511;
            long block2 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block1 & 3) << 7) | (block2 >>> 57);
            values[valuesOffset++] = (block2 >>> 48) & 511;
            values[valuesOffset++] = (block2 >>> 39) & 511;
            values[valuesOffset++] = (block2 >>> 30) & 511;
            values[valuesOffset++] = (block2 >>> 21) & 511;
            values[valuesOffset++] = (block2 >>> 12) & 511;
            values[valuesOffset++] = (block2 >>> 3) & 511;
            long block3 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block2 & 7) << 6) | (block3 >>> 58);
            values[valuesOffset++] = (block3 >>> 49) & 511;
            values[valuesOffset++] = (block3 >>> 40) & 511;
            values[valuesOffset++] = (block3 >>> 31) & 511;
            values[valuesOffset++] = (block3 >>> 22) & 511;
            values[valuesOffset++] = (block3 >>> 13) & 511;
            values[valuesOffset++] = (block3 >>> 4) & 511;
            long block4 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block3 & 15) << 5) | (block4 >>> 59);
            values[valuesOffset++] = (block4 >>> 50) & 511;
            values[valuesOffset++] = (block4 >>> 41) & 511;
            values[valuesOffset++] = (block4 >>> 32) & 511;
            values[valuesOffset++] = (block4 >>> 23) & 511;
            values[valuesOffset++] = (block4 >>> 14) & 511;
            values[valuesOffset++] = (block4 >>> 5) & 511;
            long block5 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block4 & 31) << 4) | (block5 >>> 60);
            values[valuesOffset++] = (block5 >>> 51) & 511;
            values[valuesOffset++] = (block5 >>> 42) & 511;
            values[valuesOffset++] = (block5 >>> 33) & 511;
            values[valuesOffset++] = (block5 >>> 24) & 511;
            values[valuesOffset++] = (block5 >>> 15) & 511;
            values[valuesOffset++] = (block5 >>> 6) & 511;
            long block6 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block5 & 63) << 3) | (block6 >>> 61);
            values[valuesOffset++] = (block6 >>> 52) & 511;
            values[valuesOffset++] = (block6 >>> 43) & 511;
            values[valuesOffset++] = (block6 >>> 34) & 511;
            values[valuesOffset++] = (block6 >>> 25) & 511;
            values[valuesOffset++] = (block6 >>> 16) & 511;
            values[valuesOffset++] = (block6 >>> 7) & 511;
            long block7 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block6 & 127) << 2) | (block7 >>> 62);
            values[valuesOffset++] = (block7 >>> 53) & 511;
            values[valuesOffset++] = (block7 >>> 44) & 511;
            values[valuesOffset++] = (block7 >>> 35) & 511;
            values[valuesOffset++] = (block7 >>> 26) & 511;
            values[valuesOffset++] = (block7 >>> 17) & 511;
            values[valuesOffset++] = (block7 >>> 8) & 511;
            long block8 = blocks[blocksOffset++];
            values[valuesOffset++] = ((block7 & 255) << 1) | (block8 >>> 63);
            values[valuesOffset++] = (block8 >>> 54) & 511;
            values[valuesOffset++] = (block8 >>> 45) & 511;
            values[valuesOffset++] = (block8 >>> 36) & 511;
            values[valuesOffset++] = (block8 >>> 27) & 511;
            values[valuesOffset++] = (block8 >>> 18) & 511;
            values[valuesOffset++] = (block8 >>> 9) & 511;
            values[valuesOffset++] = block8 & 511;
        }
    }

    public override void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations)
    {
        for (int i = 0; i < iterations; ++i)
        {
            long byte0 = blocks[blocksOffset++] & 0xFF;
            long byte1 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = (byte0 << 1) | (byte1 >>> 7);
            long byte2 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte1 & 127) << 2) | (byte2 >>> 6);
            long byte3 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte2 & 63) << 3) | (byte3 >>> 5);
            long byte4 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte3 & 31) << 4) | (byte4 >>> 4);
            long byte5 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte4 & 15) << 5) | (byte5 >>> 3);
            long byte6 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte5 & 7) << 6) | (byte6 >>> 2);
            long byte7 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte6 & 3) << 7) | (byte7 >>> 1);
            long byte8 = blocks[blocksOffset++] & 0xFF;
            values[valuesOffset++] = ((byte7 & 1) << 8) | byte8;
        }
    }
}