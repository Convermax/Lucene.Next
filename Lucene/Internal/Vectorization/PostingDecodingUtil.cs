using Lucene.Store;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Utility class to decode postings.
/// </summary>
public class PostingDecodingUtil
{
    /// <summary>
    /// The wrapper <see cref="IndexInput"/>.
    /// </summary>
    public readonly IndexInput @in;
    /// <summary>
    /// Sole constructor, called by sub-classes.
    /// </summary>
    internal PostingDecodingUtil(IndexInput @in)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Core methods for decoding blocks of docs / freqs / positions / offsets.
    ///
    /// <list type="bullet">
    /// <item><description>Read <c>count</c> ints.</description></item>
    /// <item><description>For all <c>i</c> &gt;= 0 so that <c>bShift - i * dec</c> &gt; 0, apply shift <c>bShift - i * dec</c> and store the result in <c>b</c> at offset <c>count * i</c>.</description></item>
    /// <item><description>Apply mask <c>cMask</c> and store the result in <c>c</c> starting at offset <c>cIndex</c>.</description></item>
    /// </list>
    /// </summary>
    public virtual void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        @in.ReadInts(c, cIndex, count);
        int maxIter = (bShift - 1) / dec;
        // Process each shift level across all elements (better for vectorization)
        for (int j = 0; j <= maxIter; ++j)
        {
            int shift = bShift - j * dec;
            int bOffset = count * j;
            // Vectorizable loop: contiguous memory access with simple operations
            for (int i = 0; i < count; ++i)
            {
                b[bOffset + i] = (c[cIndex + i] >>> shift) & bMask;
            }
        }

        // Apply mask to c array (vectorizable)
        for (int i = 0; i < count; ++i)
        {
            c[cIndex + i] &= cMask;
        }
    }
}
