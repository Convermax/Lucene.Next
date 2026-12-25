using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.MinHash;

/// <summary>
/// <para>
/// Generate min hash tokens from an incoming stream of tokens. The incoming tokens would typically
/// be 5 word shingles.
/// </para>
/// <para>
/// The number of hashes used and the number of minimum values for each hash can be set. You could
/// have 1 hash and keep the 100 lowest values or 100 hashes and keep the lowest one for each. Hashes
/// can also be bucketed in ranges over the 128-bit hash space,
/// </para>
/// <para>
/// A 128-bit hash is used internally. 5 word shingles from 10e5 words generate 10e25 combinations
/// So a 64 bit hash would have collisions (1.8e19)
/// </para>
/// <para>
/// When using different hashes 32 bits are used for the hash position leaving scope for 8e28
/// unique hashes. A single hash will use all 128 bits.
/// </para>
/// </summary>
public class MinHashFilter : TokenFilter
{
    private static readonly int HASH_CACHE_SIZE = 512;
    private static readonly LongPair[] cachedIntHashes = new LongPair[HASH_CACHE_SIZE];
    public static readonly int DEFAULT_HASH_COUNT = 1;
    public static readonly int DEFAULT_HASH_SET_SIZE = 1;
    public static readonly int DEFAULT_BUCKET_COUNT = 512;
    internal static readonly string MIN_HASH_TYPE = "MIN_HASH";
    private readonly IList<IList<FixedSizeTreeSet<LongPair>>> minHashSets;
    private readonly int hashSetSize;
    private readonly int bucketCount;
    private readonly int hashCount;
    private bool requiresInitialisation = true;
    private State endState;
    private int hashPosition = -1;
    private int bucketPosition = -1;
    private long bucketSize;
    private readonly bool withRotation;
    private int endOffset;
    private bool exhausted = false;
    private readonly ICharTermAttribute termAttribute;
    private readonly IOffsetAttribute offsetAttribute;
    private readonly ITypeAttribute typeAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly IPositionLengthAttribute posLenAttribute;
    static MinHashFilter()
    {
        for (int i = 0; i < HASH_CACHE_SIZE; i++)
        {
            cachedIntHashes[i] = new LongPair();
            Murmurhash3_x64_128(GetBytes(i), 0, 4, 0, cachedIntHashes[i]);
        }
    }

    internal static byte[] GetBytes(int i)
    {
        byte[] answer = new byte[4];
        BitUtil.VH_BE_INT.Set(answer, 0, i);
        return answer;
    }

    /// <summary>
    /// create a MinHash filter
    /// </summary>
    /// <param name = "input">the token stream</param>
    /// <param name = "hashCount">the no. of hashes</param>
    /// <param name = "bucketCount">the no. of buckets for hashing</param>
    /// <param name = "hashSetSize">the no. of min hashes to keep</param>
    /// <param name = "withRotation">whether rotate or not hashes while incrementing tokens</param>
    public MinHashFilter(TokenStream input, int hashCount, int bucketCount, int hashSetSize, bool withRotation) : base(input)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        typeAttribute = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAttribute = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        if (hashCount <= 0)
        {
            throw new ArgumentException("hashCount must be greater than zero");
        }

        if (bucketCount <= 0)
        {
            throw new ArgumentException("bucketCount must be greater than zero");
        }

        if (hashSetSize <= 0)
        {
            throw new ArgumentException("hashSetSize must be greater than zero");
        }

        this.hashCount = hashCount;
        this.bucketCount = bucketCount;
        this.hashSetSize = hashSetSize;
        this.withRotation = withRotation;
        this.bucketSize = (1L << 32) / bucketCount;
        if ((1L << 32) % bucketCount != 0)
        {
            bucketSize++;
        }

        minHashSets = new List<IList<FixedSizeTreeSet<LongPair>>>(this.hashCount);
        for (int i = 0; i < this.hashCount; i++)
        {
            List<FixedSizeTreeSet<LongPair>> buckets = new List<FixedSizeTreeSet<LongPair>>(this.bucketCount);
            minHashSets.Add(buckets);
            for (int j = 0; j < this.bucketCount; j++)
            {
                FixedSizeTreeSet<LongPair> minSet = new FixedSizeTreeSet<LongPair>(this.hashSetSize);
                buckets.Add(minSet);
            }
        }

        DoRest();
    }

    public override bool IncrementToken()
    {
        int positionIncrement = 0;
        if (requiresInitialisation)
        {
            requiresInitialisation = false;
            bool found = false;
            // First time through so we pull and hash everything
            while (input.IncrementToken())
            {
                found = true;
                string current = new string(termAttribute.Buffer, 0, termAttribute.Length);
                for (int i = 0; i < hashCount; i++)
                {
                    byte[] bytes = current.GetBytes(Encoding.Unicode);
                    LongPair hash = new LongPair();
                    Murmurhash3_x64_128(bytes, 0, bytes.Length, 0, hash);
                    LongPair rehashed = CombineOrdered(hash, GetIntHash(i));
                    minHashSets[i][(int)((rehashed.val2 >>> 32) / bucketSize)].Add(rehashed);
                }

                endOffset = offsetAttribute.EndOffset();
            }

            exhausted = true;
            input.End();
            // We need the end state so an underlying shingle filter can have its state restored
            // correctly.
            endState = CaptureState();
            if (!found)
            {
                return false;
            }

            positionIncrement = 1;
            // fix up any wrap around bucket values. ...
            if (withRotation && (hashSetSize == 1))
            {
                for (int hashLoop = 0; hashLoop < hashCount; hashLoop++)
                {
                    for (int bucketLoop = 0; bucketLoop < bucketCount; bucketLoop++)
                    {
                        if (minHashSets[hashLoop][bucketLoop].Count() == 0)
                        {
                            for (int bucketOffset = 1; bucketOffset < bucketCount; bucketOffset++)
                            {
                                if (minHashSets[hashLoop][(bucketLoop + bucketOffset) % bucketCount].Count() > 0)
                                {
                                    LongPair replacementHash = minHashSets[hashLoop][(bucketLoop + bucketOffset) % bucketCount].First();
                                    minHashSets[hashLoop][bucketLoop].Add(replacementHash);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        ClearAttributes();
        while (hashPosition < hashCount)
        {
            if (hashPosition == -1)
            {
                hashPosition++;
            }
            else
            {
                while (bucketPosition < bucketCount)
                {
                    if (bucketPosition == -1)
                    {
                        bucketPosition++;
                    }
                    else
                    {
                        LongPair hash = minHashSets[hashPosition][bucketPosition].PollFirst();
                        if (hash != null)
                        {
                            termAttribute.SetEmpty();
                            if (hashCount > 1)
                            {
                                termAttribute.Append(Int0(hashPosition));
                                termAttribute.Append(Int1(hashPosition));
                            }

                            long high = hash.val2;
                            termAttribute.Append(Long0(high));
                            termAttribute.Append(Long1(high));
                            termAttribute.Append(Long2(high));
                            termAttribute.Append(Long3(high));
                            long low = hash.val1;
                            termAttribute.Append(Long0(low));
                            termAttribute.Append(Long1(low));
                            if (hashCount == 1)
                            {
                                termAttribute.Append(Long2(low));
                                termAttribute.Append(Long3(low));
                            }

                            posIncAttribute.SetPositionIncrement(positionIncrement);
                            offsetAttribute.SetOffset(0, endOffset);
                            typeAttribute.SetType(MIN_HASH_TYPE);
                            posLenAttribute.SetPositionLength(1);
                            return true;
                        }
                        else
                        {
                            bucketPosition++;
                        }
                    }
                }

                bucketPosition = -1;
                hashPosition++;
            }
        }

        return false;
    }

    private static LongPair GetIntHash(int i)
    {
        if (i < HASH_CACHE_SIZE)
        {
            return cachedIntHashes[i];
        }
        else
        {
            LongPair answer = new LongPair();
            Murmurhash3_x64_128(GetBytes(i), 0, 4, 0, answer);
            return answer;
        }
    }

    public override void End()
    {
        if (!exhausted)
        {
            input.End();
        }

        RestoreState(endState);
    }

    public override void Reset()
    {
        base.Reset();
        DoRest();
    }

    private void DoRest()
    {
        for (int i = 0; i < hashCount; i++)
        {
            for (int j = 0; j < bucketCount; j++)
            {
                minHashSets[i][j].Clear();
            }
        }

        endState = null;
        hashPosition = -1;
        bucketPosition = -1;
        requiresInitialisation = true;
        exhausted = false;
    }

    private static char Long0(long x)
    {
        return (char)(x >> 48);
    }

    private static char Long1(long x)
    {
        return (char)(x >> 32);
    }

    private static char Long2(long x)
    {
        return (char)(x >> 16);
    }

    private static char Long3(long x)
    {
        return (char)x;
    }

    private static char Int0(int x)
    {
        return (char)(x >> 16);
    }

    private static char Int1(int x)
    {
        return (char)x;
    }

    internal static bool IsLessThanUnsigned(long n1, long n2)
    {
        return (n1 < n2) ^ ((n1 < 0) != (n2 < 0));
    }

    internal class FixedSizeTreeSet<E> : TreeSet<E>
        where E : IComparable<E>
    {
        /// <summary>
        /// </summary>
        private readonly int capacity;
        internal FixedSizeTreeSet() : this(20)
        {
        }

        internal FixedSizeTreeSet(int capacity) : base()
        {
            this.capacity = capacity;
        }

        public override bool Add(E toAdd)
        {
            if (capacity <= Count)
            {
                E lastElm = Last();
                if (toAdd.CompareTo(lastElm) >= 0)
                {
                    return false;
                }
                else
                {
                    PollLast();
                }
            }

            return base.Add(toAdd);
        }
    }

    private static LongPair CombineOrdered(params LongPair[] hashCodes)
    {
        LongPair result = new LongPair();
        foreach (LongPair hashCode in hashCodes)
        {
            result.val1 = result.val1 * 37 + hashCode.val1;
            result.val2 = result.val2 * 37 + hashCode.val2;
        }

        return result;
    }

    /// <summary>
    /// 128 bits of state
    /// </summary>
    internal sealed class LongPair : IComparable<LongPair>
    {
        public long val1;
        public long val2;
        /*
         * (non-Javadoc)
         *
         * @see java.lang.Comparable#compareTo(java.lang.Object)
         */
        public int CompareTo(LongPair other)
        {
            if (IsLessThanUnsigned(val2, other.val2))
            {
                return -1;
            }
            else if (val2 == other.val2)
            {
                if (IsLessThanUnsigned(val1, other.val1))
                {
                    return -1;
                }
                else if (val1 == other.val1)
                {
                    return 0;
                }
                else
                {
                    return 1;
                }
            }
            else
            {
                return 1;
            }
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            LongPair longPair = (LongPair)o;
            return val1 == longPair.val1 && val2 == longPair.val2;
        }

        public override int GetHashCode()
        {
            int result = (int)(val1 ^ (val1 >>> 32));
            result = 31 * result + (int)(val2 ^ (val2 >>> 32));
            return result;
        }
    }

    /// <summary>
    /// Gets a long from a byte buffer in little endian byte order.
    /// </summary>
    private static long GetLongLittleEndian(byte[] buf, int offset)
    {
        return ((long)buf[offset + 7] << 56) | ((buf[offset + 6] & 0xffL) << 48) | ((buf[offset + 5] & 0xffL) << 40) | ((buf[offset + 4] & 0xffL) << 32) | ((buf[offset + 3] & 0xffL) << 24) | ((buf[offset + 2] & 0xffL) << 16) | ((buf[offset + 1] & 0xffL) << 8) | (buf[offset] & 0xffL); // no shift needed
    }

    /// <summary>
    /// Returns the MurmurHash3_x64_128 hash, placing the result in "out".
    /// </summary>
    internal static void Murmurhash3_x64_128(byte[] key, int offset, int len, int seed, LongPair @out)
    {
        // The original algorithm does have a 32 bit unsigned seed.
        // We have to mask to match the behavior of the unsigned types and prevent sign extension.
        long h1 = seed & 0x00000000FFFFFFFFL;
        long h2 = seed & 0x00000000FFFFFFFFL;
        long c1 = unchecked((long)0x87c37b91114253d5L);
        long c2 = 0x4cf5ad432745937fL;
        // round down to 16 byte block
        int roundedEnd = unchecked((int)(offset + (len & 0xFFFFFFF0)));
        for (int i = offset; i < roundedEnd; i += 16)
        {
            long subk1 = GetLongLittleEndian(key, i);
            long subk2 = GetLongLittleEndian(key, i + 8);
            subk1 *= c1;
            subk1 = LongUtils.RotateLeft(subk1, 31);
            subk1 *= c2;
            h1 ^= subk1;
            h1 = LongUtils.RotateLeft(h1, 27);
            h1 += h2;
            h1 = h1 * 5 + 0x52dce729;
            subk2 *= c2;
            subk2 = LongUtils.RotateLeft(subk2, 33);
            subk2 *= c1;
            h2 ^= subk2;
            h2 = LongUtils.RotateLeft(h2, 31);
            h2 += h1;
            h2 = h2 * 5 + 0x38495ab5;
        }

        long k1 = 0;
        long k2 = 0;
        switch (len & 15)
        {
            case 15:
                k2 = (key[roundedEnd + 14] & 0xffL) << 48;
                goto case 14;
            case 14:
                k2 |= (key[roundedEnd + 13] & 0xffL) << 40;
                goto case 13;
            case 13:
                k2 |= (key[roundedEnd + 12] & 0xffL) << 32;
                goto case 12;
            case 12:
                k2 |= (key[roundedEnd + 11] & 0xffL) << 24;
                goto case 11;
            case 11:
                k2 |= (key[roundedEnd + 10] & 0xffL) << 16;
                goto case 10;
            case 10:
                k2 |= (key[roundedEnd + 9] & 0xffL) << 8;
                goto case 9;
            case 9:
                k2 |= (key[roundedEnd + 8] & 0xffL);
                k2 *= c2;
                k2 = LongUtils.RotateLeft(k2, 33);
                k2 *= c1;
                h2 ^= k2;
                goto case 8;
            case 8:
                k1 = ((long)key[roundedEnd + 7]) << 56;
                goto case 7;
            case 7:
                k1 |= (key[roundedEnd + 6] & 0xffL) << 48;
                goto case 6;
            case 6:
                k1 |= (key[roundedEnd + 5] & 0xffL) << 40;
                goto case 5;
            case 5:
                k1 |= (key[roundedEnd + 4] & 0xffL) << 32;
                goto case 4;
            case 4:
                k1 |= (key[roundedEnd + 3] & 0xffL) << 24;
                goto case 3;
            case 3:
                k1 |= (key[roundedEnd + 2] & 0xffL) << 16;
                goto case 2;
            case 2:
                k1 |= (key[roundedEnd + 1] & 0xffL) << 8;
                goto case 1;
            case 1:
                k1 |= (key[roundedEnd] & 0xffL);
                k1 *= c1;
                k1 = LongUtils.RotateLeft(k1, 31);
                k1 *= c2;
                h1 ^= k1;
                break;
        }

        h1 ^= len;
        h2 ^= len;
        h1 += h2;
        h2 += h1;
        h1 = Fmix64(h1);
        h2 = Fmix64(h2);
        h1 += h2;
        h2 += h1;
        @out.val1 = h1;
        @out.val2 = h2;
    }

    private static long Fmix64(long k)
    {
        k ^= k >>> 33;
        k *= unchecked((long)0xff51afd7ed558ccdL);
        k ^= k >>> 33;
        k *= unchecked((long)0xc4ceb9fe1a85ec53L);
        k ^= k >>> 33;
        return k;
    }
}
