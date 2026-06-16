using Lucene.Store;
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

namespace Lucene.Internal.Vectorization;
internal sealed class MemorySegmentPostingDecodingUtil : PostingDecodingUtil
{
    private static readonly VectorSpecies<int> INT_SPECIES = PanamaVectorConstants.PRERERRED_INT_SPECIES;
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
        if (count < INT_SPECIES.length())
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
        int loopBound = INT_SPECIES.LoopBound(count - 1);
        for (int i = 0; i < loopBound; i += INT_SPECIES.length(), offset += INT_SPECIES.length() * sizeof(int))
        {
            IntVector vector = IntVector.FromMemorySegment(INT_SPECIES, memorySegment, offset, ByteOrder.LittleEndian);
            Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
            vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        }

        // Handle the tail by reading a vector that is aligned with `count` on the right side.
        int i = count - INT_SPECIES.length();
        offset = endOffset - INT_SPECIES.length() * sizeof(int);
        IntVector vector = IntVector.FromMemorySegment(INT_SPECIES, memorySegment, offset, ByteOrder.LittleEndian);
        Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
        vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        @in.Seek(endOffset);
    }
}