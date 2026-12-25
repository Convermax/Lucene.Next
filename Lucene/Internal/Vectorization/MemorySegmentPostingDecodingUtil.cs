using Lucene.Store;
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

namespace Lucene.Internal.Vectorization;

internal sealed class MemorySegmentPostingDecodingUtil : PostingDecodingUtil
{
    private static readonly VectorSpecies<int> IntSpecies = PanamaVectorConstants.PrererredIntSpecies;
    private readonly MemorySegment memorySegment;
    internal MemorySegmentPostingDecodingUtil(IndexInput @in, MemorySegment memorySegment) : base(@in)
    {
        this.memorySegment = memorySegment;
    }

    private static void Shift(IntVector vector, int bShift, int dec, int maxIter, int bMask, int[] b, int count, int i)
    {
        for (int j = 0; j <= maxIter; ++j)
        {
            vector.Lanewise(VectorOperators.LSHR, bShift - j * dec).Lanewise(VectorOperators.AND, bMask).IntoArray(b, count * j + i);
        }
    }

    public override void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        if (count < IntSpecies.Length)
        {
            // Not enough data to vectorize without going out-of-bounds. In practice, this branch is never
            // used if the bit width is 256, and is used for 2 and 3 bits per value if the bit width is
            // 512.
            base.SplitInts(count, b, bShift, dec, bMask, c, cIndex, cMask);
            return;
        }

        int maxIter = (bShift - 1) / dec;
        long offset = @in.GetFilePointer();
        long endOffset = offset + count * sizeof(int);
        int loopBound = IntSpecies.LoopBound(count - 1);
        for (int i = 0; i < loopBound; i += IntSpecies.Length, offset += IntSpecies.Length * sizeof(int))
        {
            IntVector vector = IntVector.FromMemorySegment(IntSpecies, memorySegment, offset, ByteOrder.LittleEndian);
            Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
            vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        }

        // Handle the tail by reading a vector that is aligned with `count` on the right side.
        int i = count - IntSpecies.Length;
        offset = endOffset - IntSpecies.Length * sizeof(int);
        IntVector vector = IntVector.FromMemorySegment(IntSpecies, memorySegment, offset, ByteOrder.LittleEndian);
        Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
        vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        @in.Seek(endOffset);
    }
}
