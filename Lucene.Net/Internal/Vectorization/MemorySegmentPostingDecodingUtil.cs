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

namespace Org.Apache.Lucene.Internal.Vectorization;
internal sealed class MemorySegmentPostingDecodingUtil : PostingDecodingUtil
{
    private static readonly VectorSpecies<long> LONG_SPECIES = PanamaVectorConstants.PRERERRED_LONG_SPECIES;
    private readonly MemorySegment memorySegment;
    internal MemorySegmentPostingDecodingUtil(IndexInput @in, MemorySegment memorySegment) : base(@in)
    {
        this.memorySegment = memorySegment;
    }

    private static void Shift(LongVector vector, int bShift, int dec, int maxIter, long bMask, long[] b, int count, int i)
    {
        for (int j = 0; j <= maxIter; ++j)
        {
            vector.Lanewise(VectorOperators.LSHR, bShift - j * dec).Lanewise(VectorOperators.AND, bMask).IntoArray(b, count * j + i);
        }
    }

    public override void SplitLongs(int count, long[] b, int bShift, int dec, long bMask, long[] c, int cIndex, long cMask)
    {
        if (count < LONG_SPECIES.length())
        {
            // Not enough data to vectorize without going out-of-bounds. In practice, this branch is never
            // used if the bit width is 256, and is used for 2 and 3 bits per value if the bit width is
            // 512.
            base.SplitLongs(count, b, bShift, dec, bMask, c, cIndex, cMask);
            return;
        }

        int maxIter = (bShift - 1) / dec;
        long offset = @in.GetFilePointer();
        long endOffset = offset + count * sizeof(long) ;
        int loopBound = LONG_SPECIES.LoopBound(count - 1);
        for (int i = 0; i < loopBound; i += LONG_SPECIES.length(), offset += LONG_SPECIES.length() * sizeof(long) )
        {
            LongVector vector = LongVector.FromMemorySegment(LONG_SPECIES, memorySegment, offset, ByteOrder.LITTLE_ENDIAN);
            Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
            vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        }

        // Handle the tail by reading a vector that is aligned with `count` on the right side.
        int i = count - LONG_SPECIES.length();
        offset = endOffset - LONG_SPECIES.length() * sizeof(long) ;
        LongVector vector = LongVector.FromMemorySegment(LONG_SPECIES, memorySegment, offset, ByteOrder.LITTLE_ENDIAN);
        Shift(vector, bShift, dec, maxIter, bMask, b, count, i);
        vector.Lanewise(VectorOperators.AND, cMask).IntoArray(c, cIndex + i);
        @in.Seek(endOffset);
    }
}