using Lucene.Store;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Codecs.Bloom;

/// <summary>
/// <para>
/// A class used to represent a set of many, potentially large, values (e.g. many long strings such
/// as URLs), using a significantly smaller amount of memory.
/// </para>
/// <para>
/// The set is "lossy" in that it cannot definitively state that is does contain a value but it
/// <i>can</i> definitively say if a value is <i>not</i> in the set. It can therefore be used as
/// a Bloom Filter. Another application of the set is that it can be used to perform fuzzy counting
/// because it can estimate reasonably accurately how many unique values are contained in the set.
/// </para>
/// <para>
/// This class is NOT threadsafe.
/// </para>
/// <para>
/// Internally a Bitset is used to record values and once a client has finished recording a stream
/// of values the <c>Downsize(float)</c> method can be used to create a suitably smaller set that
/// is sized appropriately for the number of values recorded and desired saturation levels.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FuzzySet : IAccountable
{
    /// <summary>
    /// Result from <see cref="Lucene.Codecs.Bloom.FuzzySet.Contains(BytesRef)"/>: can never return definitively YES (always
    /// MAYBE), but can sometimes definitely return NO.
    /// </summary>
    public enum ContainsResult
    {
        Maybe,
        No
    }

    private readonly FixedBitSet filter;
    private readonly int bloomSize;
    private readonly int hashCount;
    // The sizes of BitSet used are all numbers that, when expressed in binary form,
    // are all ones. This is to enable fast downsizing from one bitset to another
    // by simply ANDing each set index in one bitset with the size of the target bitset
    // - this provides a fast modulo of the number. Values previously accumulated in
    // a large bitset and then mapped to a smaller set can be looked up using a single
    // AND operation of the query term's hash rather than needing to perform a 2-step
    // translation of the query term that mirrors the stored content's reprojections.
    internal static readonly int[] usableBitSetSizes;
    static FuzzySet()
    {
        // Sizes stop at 2^30-1: a size is used as an all-ones mask, so the backing bit set needs
        // size+1 bits, and FixedBitSet addresses bits with an int.
        usableBitSetSizes = new int[25];
        for (int i = 0; i < usableBitSetSizes.Length; i++)
        {
            usableBitSetSizes[i] = (1 << (i + 6)) - 1;
        }
    }

    /// <summary>
    /// Rounds down required maxNumberOfBits to the nearest number that is made up of all ones as a
    /// binary number. Use this method where controlling memory use is paramount. Requests above the
    /// largest usable size are clamped to it.
    /// </summary>
    private static int GetNearestSetSize(long maxNumberOfBits)
    {
        int result = usableBitSetSizes[0];
        foreach (int usableBitSetSize in usableBitSetSizes)
        {
            if (usableBitSetSize <= maxNumberOfBits)
            {
                result = usableBitSetSize;
            }
        }

        return result;
    }

    public static FuzzySet CreateSetBasedOnMaxMemory(int maxNumBytes)
    {
        int setSize = GetNearestSetSize((long)maxNumBytes * (sizeof(byte) * 8));
        return new FuzzySet(new FixedBitSet(setSize + 1), setSize, 1);
    }

    /// <summary>
    /// <para>
    /// Returns a set sized to hold maxNumUniqueValues at no worse than targetMaxFpp.
    /// </para>
    /// <para>
    /// The target is best effort. A value count needing more bits than this class can address gets
    /// the largest available set, and its false-positive rate degrades from there as the value count
    /// grows, far enough that most lookups can end up false positives. Such a set still occupies its
    /// full size while rejecting correspondingly fewer values, so callers sizing well beyond the
    /// addressable range may prefer to forgo a filter entirely.
    /// </para>
    /// </summary>
    public static FuzzySet CreateOptimalSet(int maxNumUniqueValues, float targetMaxFpp)
    {
        double optimalNumBits = Math.Ceiling((maxNumUniqueValues * Math.Log(targetMaxFpp)) / Math.Log(1 / Math.Pow(2, Math.Log(2))));
        int setSize = GetNearestSetSize((long)(2 * optimalNumBits));
        // A set with no hash functions can never answer NO, so always keep at least one.
        int optimalK = Math.Max(1, (int)MathUtils.Round(((double)setSize / maxNumUniqueValues) * Math.Log(2)));
        return new FuzzySet(new FixedBitSet(setSize + 1), setSize, optimalK);
    }

    private FuzzySet(FixedBitSet filter, int bloomSize, int hashCount) : base()
    {
        this.filter = filter;
        this.bloomSize = bloomSize;
        this.hashCount = hashCount;
    }

    /// <summary>
    /// The main method required for a Bloom filter which, given a value determines set membership.
    /// Unlike a conventional set, the fuzzy set returns NO or MAYBE rather than true or false. Hash
    /// generation follows the same principles as <see cref="AddValue(BytesRef)"/>
    /// </summary>
    /// <returns>NO or MAYBE</returns>
    public virtual ContainsResult Contains(BytesRef value)
    {
        long[] hash = StringHelper.Murmurhash3_x64_128(value);
        long msb = hash[0];
        long lsb = hash[1];
        for (int i = 0; i < hashCount; i++)
        {
            // Bloom sizes are always base 2 and so can be ANDed for a fast modulo
            int bloomPos = ((int)(lsb + i * msb)) & bloomSize;
            if (filter[bloomPos] == false)
            {
                return ContainsResult.No;
            }
        }

        return ContainsResult.Maybe;
    }

    /// <summary>
    /// Serializes the data set to file using the following format:
    ///
    /// <list type="bullet">
    /// <item><description>FuzzySet --&gt;hashCount,BloomSize, NumBitSetWords,BitSetWord^NumBitSetWords</description></item>
    /// <item><description>hashCount --&gt; Uint32 The number of hash functions (k).</description></item>
    /// <item><description>BloomSize --&gt; Uint32 The modulo value used to project
    ///       hashes into the field's Bitset</description></item>
    /// <item><description>NumBitSetWords --&gt; Uint32 The number of longs (as returned
    ///       from <c>FixedBitSet.GetBits</c>)</description></item>
    /// <item><description>BitSetWord --&gt; Long A long from the array returned by
    ///       <c>FixedBitSet.GetBits</c></description></item>
    /// </list>
    /// </summary>
    /// <param name="out">Data output stream</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public virtual void Serialize(DataOutput @out)
    {
        @out.WriteVInt(hashCount);
        @out.WriteInt(bloomSize);
        long[] bits = filter.Bits;
        @out.WriteInt(bits.Length);
        for (int i = 0; i < bits.Length; i++)
        {
            // Can't used VLong encoding because cant cope with negative numbers
            // output by FixedBitSet
            @out.WriteLong(bits[i]);
        }
    }

    public static FuzzySet Deserialize(DataInput @in)
    {
        int hashCount = @in.ReadVInt();
        int bloomSize = @in.ReadInt();
        int numLongs = @in.ReadInt();
        long[] longs = new long[numLongs];
        @in.ReadLongs(longs, 0, numLongs);
        FixedBitSet bits = new FixedBitSet(longs, bloomSize + 1);
        return new FuzzySet(bits, bloomSize, hashCount);
    }

    /// <summary>
    /// Records a value in the set. The referenced bytes are hashed. From the 64-bit generated hash,
    /// two 32-bit hashes are derived from the msb and lsb which can be used to derive more hashes (see
    /// https://www.eecs.harvard.edu/~michaelm/postscripts/rsa2008.pdf). Finally, each generated hash
    /// is modulo n'd where n is the chosen size of the internal bitset.
    /// </summary>
    /// <param name = "value">the key value to be hashed</param>
    public virtual void AddValue(BytesRef value)
    {
        long[] hash = StringHelper.Murmurhash3_x64_128(value);
        long msb = hash[0];
        long lsb = hash[1];
        for (int i = 0; i < hashCount; i++)
        {
            // Bitmasking using bloomSize is effectively a modulo operation.
            int bloomPos = ((int)(lsb + i * msb)) & bloomSize;
            filter.Set(bloomPos);
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "targetMaxSaturation">A number between 0 and 1 describing the % of bits that would ideally
    ///     be set in the result. Lower values have better accuracy but require more space.</param>
    /// <returns>a smaller FuzzySet or null if the current set is already over-saturated</returns>
    public virtual FuzzySet Downsize(float targetMaxSaturation)
    {
        int numBitsSet = filter.Cardinality();
        FixedBitSet rightSizedBitSet = filter;
        int rightSizedBitSetSize = bloomSize;
        // Hopefully find a smaller size bitset into which we can project accumulated values while
        // maintaining desired saturation level
        for (int i = 0; i < usableBitSetSizes.Length; i++)
        {
            int candidateBitsetSize = usableBitSetSizes[i];
            float candidateSaturation = (float)numBitsSet / (float)candidateBitsetSize;
            if (candidateSaturation <= targetMaxSaturation)
            {
                rightSizedBitSetSize = candidateBitsetSize;
                break;
            }
        }

        // Re-project the numbers to a smaller space if necessary
        if (rightSizedBitSetSize < bloomSize)
        {
            // Reset the choice of bitset to the smaller version
            rightSizedBitSet = new FixedBitSet(rightSizedBitSetSize + 1);
            // Map across the bits from the large set to the smaller one
            int bitIndex = 0;
            do
            {
                bitIndex = filter.NextSetBit(bitIndex);
                if (bitIndex != DocIdSetIterator.NoMoreDocs)
                {
                    // Project the larger number into a smaller one effectively
                    // modulo-ing by using the target bitset size as a mask
                    int downSizedBitIndex = bitIndex & rightSizedBitSetSize;
                    rightSizedBitSet.Set(downSizedBitIndex);
                    bitIndex++;
                }
            }
            while ((bitIndex >= 0) && (bitIndex <= bloomSize));
        }
        else
        {
            return null;
        }

        return new FuzzySet(rightSizedBitSet, rightSizedBitSetSize, hashCount);
    }

    public virtual int EstimatedUniqueValues
    {
        get
        {
            double setSizeAsDouble = bloomSize;
            double numRecordedBitsAsDouble = filter.Cardinality();
            double hashCountAsDouble = hashCount;
            double saturation = numRecordedBitsAsDouble / setSizeAsDouble;
            double logInverseSaturation = Math.Log(1 - saturation) * -1;
            return (int)(setSizeAsDouble * logInverseSaturation / hashCountAsDouble);
        }
    }

    public virtual float TargetMaxSaturation => 0.5F;

    public virtual float Saturation
    {
        get
        {
            int numBitsSet = filter.Cardinality();
            return (float)numBitsSet / (float)bloomSize;
        }
    }

    public virtual long RamBytesUsed => RamUsageEstimator.SizeOf(filter.Bits);

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(k=" + hashCount + ", bits=" + filter.Cardinality() + "/" + filter.Length + ")";
    }
}
