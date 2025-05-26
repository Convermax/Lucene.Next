using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Bloom;
public class FuzzySet : Accountable
{
    /// <summary>
    /// Result from {@link FuzzySet#contains(BytesRef)}: can never return definitively YES (always
    /// MAYBE), but can sometimes definitely return NO.
    /// </summary>
    public enum ContainsResult
    {
        MAYBE,
        NO
    }

    private HashFunction hashFunction;
    private FixedBitSet filter;
    private int bloomSize;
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
        usableBitSetSizes = new int[26];
        for (int i = 0; i < usableBitSetSizes.Length; i++)
        {
            usableBitSetSizes[i] = (1 << (i + 6)) - 1;
        }
    }

    /// <summary>
    /// Rounds down required maxNumberOfBits to the nearest number that is made up of all ones as a
    /// binary number. Use this method where controlling memory use is paramount.
    /// </summary>
    public static int GetNearestSetSize(int maxNumberOfBits)
    {
        int result = usableBitSetSizes[0];
        for (int i = 0; i < usableBitSetSizes.Length; i++)
        {
            if (usableBitSetSizes[i] <= maxNumberOfBits)
            {
                result = usableBitSetSizes[i];
            }
        }

        return result;
    }

    /// <summary>
    /// Use this method to choose a set size where accuracy (low content saturation) is more important
    /// than deciding how much memory to throw at the problem.
    /// </summary>
    /// <param name = "desiredSaturation">A number between 0 and 1 expressing the % of bits set once all values
    ///     have been recorded</param>
    /// <returns>The size of the set nearest to the required size</returns>
    public static int GetNearestSetSize(int maxNumberOfValuesExpected, float desiredSaturation)
    {
        // Iterate around the various scales of bitset from smallest to largest looking for the first
        // that
        // satisfies value volumes at the chosen saturation level
        for (int i = 0; i < usableBitSetSizes.Length; i++)
        {
            int numSetBitsAtDesiredSaturation = (int)((usableBitSetSizes[i] * desiredSaturation));
            int estimatedNumUniqueValues = GetEstimatedNumberUniqueValuesAllowingForCollisions(usableBitSetSizes[i], numSetBitsAtDesiredSaturation);
            if (estimatedNumUniqueValues > maxNumberOfValuesExpected)
            {
                return usableBitSetSizes[i];
            }
        }

        return -1;
    }

    public static FuzzySet CreateSetBasedOnMaxMemory(int maxNumBytes)
    {
        int setSize = GetNearestSetSize(maxNumBytes);
        return new FuzzySet(new FixedBitSet(setSize + 1), setSize, 1);
    }

    public static FuzzySet CreateSetBasedOnQuality(int maxNumUniqueValues, float desiredMaxSaturation, int version)
    {
        int setSize = GetNearestSetSize(maxNumUniqueValues, desiredMaxSaturation);
        return new FuzzySet(new FixedBitSet(setSize + 1), setSize, 1);
    }

    public static FuzzySet CreateOptimalSet(int maxNumUniqueValues, float targetMaxFpp)
    {
        int setSize = (int)(Math.Ceil((maxNumUniqueValues * Math.Log(targetMaxFpp)) / Math.Log(1 / Math.Pow(2, Math.Log(2)))));
        setSize = GetNearestSetSize(2 * setSize);
        int optimalK = (int)(Math.Round(((double)(setSize) / maxNumUniqueValues) * Math.Log(2)));
        return new FuzzySet(new FixedBitSet(setSize + 1), setSize, optimalK);
    }

    private FuzzySet(FixedBitSet filter, int bloomSize, int hashCount) : base()
    {
        this.filter = filter;
        this.bloomSize = bloomSize;
        this.hashFunction = MurmurHash64.INSTANCE;
        this.hashCount = hashCount;
    }

    /// <summary>
    /// The main method required for a Bloom filter which, given a value determines set membership.
    /// Unlike a conventional set, the fuzzy set returns NO or MAYBE rather than true or false. Hash
    /// generation follows the same principles as {@link #addValue(BytesRef)}
    /// </summary>
    /// <returns>NO or MAYBE</returns>
    public virtual ContainsResult Contains(BytesRef value)
    {
        long hash = hashFunction.Hash(value);
        int msb = (int)((hash >>> (sizeof(int) * 8)));
        int lsb = (int)(hash);
        for (int i = 0; i < hashCount; i++)
        {
            int bloomPos = (lsb + i * msb);
            if (!MayContainValue(bloomPos))
            {
                return ContainsResult.NO;
            }
        }

        return ContainsResult.MAYBE;
    }

    /// <summary>
    /// Serializes the data set to file using the following format:
    /// 
    /// <ul>
    ///   <li>FuzzySet --&gt;hashCount,BloomSize, NumBitSetWords,BitSetWord<sup>NumBitSetWords</sup>
    ///   <li>hashCount --&gt; {@link DataOutput#writeVInt Uint32} The number of hash functions (k).
    ///   <li>BloomSize --&gt; {@link DataOutput#writeInt Uint32} The modulo value used to project
    ///       hashes into the field's Bitset
    ///   <li>NumBitSetWords --&gt; {@link DataOutput#writeInt Uint32} The number of longs (as returned
    ///       from {@link FixedBitSet#getBits})
    ///   <li>BitSetWord --&gt; {@link DataOutput#writeLong Long} A long from the array returned by
    ///       {@link FixedBitSet#getBits}
    /// </ul>
    /// </summary>
    /// <param name = "out">Data output stream</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public virtual void Serialize(Org.Apache.Lucene.Store.DataOutput @out)
    {
        @out.WriteVInt(hashCount);
        @out.WriteInt(bloomSize);
        long[] bits = filter.GetBits();
        @out.WriteInt(bits.Length);
        for (int i = 0; i < bits.Length; i++)
        {
            // Can't used VLong encoding because cant cope with negative numbers
            // output by FixedBitSet
            @out.WriteLong(bits[i]);
        }
    }

    public static FuzzySet Deserialize(Org.Apache.Lucene.Store.DataInput @in)
    {
        int hashCount = @in.ReadVInt();
        int bloomSize = @in.ReadInt();
        int numLongs = @in.ReadInt();
        long[] longs = new long[numLongs];
        for (int i = 0; i < numLongs; i++)
        {
            longs[i] = @in.ReadLong();
        }

        FixedBitSet bits = new FixedBitSet(longs, bloomSize + 1);
        return new FuzzySet(bits, bloomSize, hashCount);
    }

    private bool MayContainValue(int aHash)
    {
        // Bloom sizes are always base 2 and so can be ANDed for a fast modulo
        int pos = aHash & bloomSize;
        return filter[pos];
    }

    /// <summary>
    /// Records a value in the set. The referenced bytes are hashed. From the 64-bit generated hash,
    /// two 32-bit hashes are derived from the msb and lsb which can be used to derive more hashes (see
    /// https://www.eecs.harvard.edu/~michaelm/postscripts/rsa2008.pdf). Finally, each generated hash
    /// is modulo n'd where n is the chosen size of the internal bitset.
    /// </summary>
    /// <param name = "value">the key value to be hashed</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public virtual void AddValue(BytesRef value)
    {
        long hash = hashFunction.Hash(value);
        int msb = (int)((hash >>> (sizeof(int) * 8)));
        int lsb = (int)(hash);
        for (int i = 0; i < hashCount; i++)
        {
            // Bitmasking using bloomSize is effectively a modulo operation.
            int bloomPos = (lsb + i * msb) & bloomSize;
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
            float candidateSaturation = (float)(numBitsSet) / (float)(candidateBitsetSize);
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
                if (bitIndex != DocIdSetIterator.NO_MORE_DOCS)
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

    public virtual int GetEstimatedUniqueValues()
    {
        return GetEstimatedNumberUniqueValuesAllowingForCollisions(bloomSize, filter.Cardinality());
    }

    // Given a set size and a the number of set bits, produces an estimate of the number of unique
    // values recorded
    public static int GetEstimatedNumberUniqueValuesAllowingForCollisions(int setSize, int numRecordedBits)
    {
        double setSizeAsDouble = setSize;
        double numRecordedBitsAsDouble = numRecordedBits;
        double saturation = numRecordedBitsAsDouble / setSizeAsDouble;
        double logInverseSaturation = Math.Log(1 - saturation) * -1;
        return (int)((setSizeAsDouble * logInverseSaturation));
    }

    public virtual float GetTargetMaxSaturation()
    {
        return 0.5F;
    }

    public virtual float GetSaturation()
    {
        int numBitsSet = filter.Cardinality();
        return (float)(numBitsSet) / (float)(bloomSize);
    }

    public virtual long RamBytesUsed()
    {
        return RamUsageEstimator.SizeOf(filter.GetBits());
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(hash=" + hashFunction + ", k=" + hashCount + ", bits=" + filter.Cardinality() + "/" + filter.Length() + ")";
    }
}