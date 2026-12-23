using System.Numerics;
using System.Runtime.InteropServices;
using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// The .NET counterpart of Java's MemorySegmentPostingDecodingUtil.
/// </summary>
internal sealed class SimdPostingDecodingUtil : PostingDecodingUtil
{
    internal SimdPostingDecodingUtil(IndexInput @in) : base(@in)
    {
    }

    public override void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        @in.ReadInts(c, cIndex, count);
        var ints = c.AsSpan(cIndex, count);
        var vectors = MemoryMarshal.Cast<int, Vector<int>>(ints);
        int tail = vectors.Length * Vector<int>.Count;
        int maxIter = (bShift - 1) / dec;
        var bMasks = new Vector<int>(bMask);
        for (int j = 0; j <= maxIter; ++j)
        {
            int shift = bShift - j * dec;
            var output = b.AsSpan(count * j, count);
            var outputs = MemoryMarshal.Cast<int, Vector<int>>(output)[..vectors.Length];
            for (int i = 0; i < vectors.Length; ++i)
            {
                outputs[i] = (vectors[i] >>> shift) & bMasks;
            }

            for (int i = tail; i < ints.Length; ++i)
            {
                output[i] = (ints[i] >>> shift) & bMask;
            }
        }

        var cMasks = new Vector<int>(cMask);
        for (int i = 0; i < vectors.Length; ++i)
        {
            vectors[i] &= cMasks;
        }

        for (int i = tail; i < ints.Length; ++i)
        {
            ints[i] &= cMask;
        }
    }
}
