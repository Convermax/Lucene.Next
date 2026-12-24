namespace Lucene.Util;

/// <summary>
/// <para>
/// Radix selector.
/// </para>
/// <para>
/// This implementation works similarly to a MSB radix sort except that it only recurses into the
/// sub partition that contains the desired value.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class RadixSelector : Selector
{
    // after that many levels of recursion we fall back to introselect anyway
    // this is used as a protection against the fact that radix sort performs
    // worse when there are long common prefixes (probably because of cache
    // locality)
    private static readonly int LEVEL_THRESHOLD = 8;
    // size of histograms: 256 + 1 to indicate that the string is finished
    private static readonly int HISTOGRAM_SIZE = 257;
    // buckets below this size will be sorted with introselect
    private static readonly int LENGTH_THRESHOLD = 100;
    // we store one histogram per recursion level
    private readonly int[] histogram = new int[HISTOGRAM_SIZE];
    private readonly int[] commonPrefix;
    private readonly int maxLength;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name="maxLength">the maximum length of keys, pass <c>int.MAX_VALUE</c> if unknown.</param>
    protected RadixSelector(int maxLength)
    {
        this.maxLength = maxLength;
        this.commonPrefix = new int[Math.Min(24, maxLength)];
    }

    /// <summary>
    /// Return the k-th byte of the entry at index <c>i</c>, or <c>-1</c> if its length is less than
    /// or equal to <c>k</c>. This may only be called with a value of <c>k</c> between <c>0</c>
    /// included and <c>maxLength</c> excluded.
    /// </summary>
    protected abstract int ByteAt(int i, int k);
    /// <summary>
    /// Get a fall-back selector which may assume that the first <c>d</c> bytes of all compared
    /// strings are equal. This fallback selector is used when the range becomes narrow or when the
    /// maximum level of recursion has been exceeded.
    /// </summary>
    protected virtual Selector GetFallbackSelector(int d)
    {
        return new AnonymousIntroSelector(this, d);
    }

    private sealed class AnonymousIntroSelector : IntroSelector
    {
        public override void Swap(int i, int j)
        {
            this.pclass.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            for (int o = d; o < this.pclass.maxLength; ++o)
            {
                int b1 = this.pclass.ByteAt(i, o);
                int b2 = this.pclass.ByteAt(j, o);
                if (b1 != b2)
                {
                    return b1 - b2;
                }
                else if (b1 == -1)
                {
                    break;
                }
            }

            return 0;
        }

        public override void SetPivot(int i)
        {
            pivot.SetLength(0);
            for (int o = d; o < this.pclass.maxLength; ++o)
            {
                int b = this.pclass.ByteAt(i, o);
                if (b == -1)
                {
                    break;
                }

                pivot.Append((byte)b);
            }
        }

        public override int ComparePivot(int j)
        {
            for (int o = 0; o < pivot.Length(); ++o)
            {
                int b1 = pivot.ByteAt(o) & 0xff;
                int b2 = this.pclass.ByteAt(j, d + o);
                if (b1 != b2)
                {
                    return b1 - b2;
                }
            }

            if (d + pivot.Length() == this.pclass.maxLength)
            {
                return 0;
            }

            return -1 - this.pclass.ByteAt(j, d + pivot.Length());
        }

        private readonly BytesRefBuilder pivot = new BytesRefBuilder();
        private readonly RadixSelector pclass;
        private readonly int d;
        public AnonymousIntroSelector(RadixSelector pclass, int d)
        {
            this.pclass = pclass;
            this.d = d;
        }
    }

    public override void Select(int from, int to, int k)
    {
        CheckArgs(from, to, k);
        Select(from, to, k, 0, 0);
    }

    private void Select(int from, int to, int k, int d, int l)
    {
        if (to - from <= LENGTH_THRESHOLD || l >= LEVEL_THRESHOLD)
        {
            GetFallbackSelector(d).Select(from, to, k);
        }
        else
        {
            RadixSelect(from, to, k, d, l);
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "d">the character number to compare</param>
    /// <param name = "l">the level of recursion</param>
    private void RadixSelect(int from, int to, int k, int d, int l)
    {
        int[] histogram = this.histogram;
        Arrays.Fill(histogram, 0);
        int commonPrefixLength = ComputeCommonPrefixLengthAndBuildHistogram(from, to, d, histogram);
        if (commonPrefixLength > 0)
        {
            // if there are no more chars to compare or if all entries fell into the
            // first bucket (which means strings are shorter than d) then we are done
            // otherwise recurse
            if (d + commonPrefixLength < maxLength && histogram[0] < to - from)
            {
                RadixSelect(from, to, k, d + commonPrefixLength, l);
            }

            return;
        }

        if (Asserts.Enabled && !AssertHistogram(commonPrefixLength, histogram))
            throw new InvalidOperationException("AssertHistogram(commonPrefixLength,histogram)");
        int bucketFrom = from;
        for (int bucket = 0; bucket < HISTOGRAM_SIZE; ++bucket)
        {
            int bucketTo = bucketFrom + histogram[bucket];
            if (bucketTo > k)
            {
                Partition(from, to, bucket, bucketFrom, bucketTo, d);
                if (bucket != 0 && d + 1 < maxLength)
                {
                    // all elements in bucket 0 are equal so we only need to recurse if bucket != 0
                    Select(bucketFrom, bucketTo, k, d + 1, l + 1);
                }

                return;
            }

            bucketFrom = bucketTo;
        }

        throw new InvalidOperationException("Unreachable code");
    }

    // only used from assert
    private bool AssertHistogram(int commonPrefixLength, int[] histogram)
    {
        int numberOfUniqueBytes = 0;
        foreach (int freq in histogram)
        {
            if (freq > 0)
            {
                numberOfUniqueBytes++;
            }
        }

        if (numberOfUniqueBytes == 1)
        {
            if (Asserts.Enabled && !(commonPrefixLength >= 1))
                throw new InvalidOperationException("commonPrefixLength>=1");
        }
        else
        {
            if (Asserts.Enabled && !(commonPrefixLength == 0))
                throw new InvalidOperationException("commonPrefixLength==0");
        }

        return true;
    }

    /// <summary>
    /// Return a number for the k-th character between 0 and <see cref="HISTOGRAM_SIZE"/>.
    /// </summary>
    private int GetBucket(int i, int k)
    {
        return ByteAt(i, k) + 1;
    }

    // This method, and its namesakes, have been manually split to work around a JVM crash.
    // See https://github.com/apache/lucene/issues/12898
    /// <summary>
    /// Build a histogram of the number of values per <see cref="GetBucket(int, int)">bucket</see> and return a
    /// common prefix length for all visited values.
    /// </summary>
    /// <seealso cref="BuildHistogram"/>
    private int ComputeCommonPrefixLengthAndBuildHistogram(int from, int to, int k, int[] histogram)
    {
        int commonPrefixLength = ComputeInitialCommonPrefixLength(from, k);
        return ComputeCommonPrefixLengthAndBuildHistogramPart1(from, to, k, histogram, commonPrefixLength);
    }

    // This method, and its namesakes, have been manually split to work around a JVM crash.
    private int ComputeInitialCommonPrefixLength(int from, int k)
    {
        int[] commonPrefix = this.commonPrefix;
        int commonPrefixLength = Math.Min(commonPrefix.Length, maxLength - k);
        for (int j = 0; j < commonPrefixLength; ++j)
        {
            int b = ByteAt(from, k + j);
            commonPrefix[j] = b;
            if (b == -1)
            {
                commonPrefixLength = j + 1;
                break;
            }
        }

        return commonPrefixLength;
    }

    // This method, and its namesakes, have been manually split to work around a JVM crash.
    private int ComputeCommonPrefixLengthAndBuildHistogramPart1(int from, int to, int k, int[] histogram, int commonPrefixLength)
    {
        int[] commonPrefix = this.commonPrefix;
        int i;
        for (i = from + 1; i < to; ++i)
        {
            for (int j = 0; j < commonPrefixLength; ++j)
            {
                int b = ByteAt(i, k + j);
                if (b != commonPrefix[j])
                {
                    commonPrefixLength = j;
                    if (commonPrefixLength == 0)
                    {
                        // we have no common prefix
                        histogram[commonPrefix[0] + 1] = i - from;
                        histogram[b + 1] = 1;
                        goto outer;
                    }

                    break;
                }
            }
        }
    outer:

        return ComputeCommonPrefixLengthAndBuildHistogramPart2(from, to, k, histogram, commonPrefixLength, i);
    }

    // This method, and its namesakes, have been manually split to work around a JVM crash.
    private int ComputeCommonPrefixLengthAndBuildHistogramPart2(int from, int to, int k, int[] histogram, int commonPrefixLength, int i)
    {
        if (i < to)
        {
            // the loop got broken because there is no common prefix
            if (Asserts.Enabled && !(commonPrefixLength == 0))
                throw new InvalidOperationException("commonPrefixLength==0");
            BuildHistogram(i + 1, to, k, histogram);
        }
        else
        {
            if (Asserts.Enabled && !(commonPrefixLength > 0))
                throw new InvalidOperationException("commonPrefixLength>0");
            histogram[commonPrefix[0] + 1] = to - from;
        }

        return commonPrefixLength;
    }

    /// <summary>
    /// Build an histogram of the k-th characters of values occurring between offsets <c>from</c> and
    /// <c>to</c>, using <see cref="GetBucket"/>.
    /// </summary>
    private void BuildHistogram(int from, int to, int k, int[] histogram)
    {
        for (int i = from; i < to; ++i)
        {
            histogram[GetBucket(i, k)]++;
        }
    }

    /// <summary>
    /// Reorder elements so that all of them that fall into <c>bucket</c> are between offsets <c>bucketFrom</c> and <c>bucketTo</c>.
    /// </summary>
    private void Partition(int from, int to, int bucket, int bucketFrom, int bucketTo, int d)
    {
        int left = from;
        int right = to - 1;
        int slot = bucketFrom;
        for (; ; )
        {
            int leftBucket = GetBucket(left, d);
            int rightBucket = GetBucket(right, d);
            while (leftBucket <= bucket && left < bucketFrom)
            {
                if (leftBucket == bucket)
                {
                    Swap(left, slot++);
                }
                else
                {
                    ++left;
                }

                leftBucket = GetBucket(left, d);
            }

            while (rightBucket >= bucket && right >= bucketTo)
            {
                if (rightBucket == bucket)
                {
                    Swap(right, slot++);
                }
                else
                {
                    --right;
                }

                rightBucket = GetBucket(right, d);
            }

            if (left < bucketFrom && right >= bucketTo)
            {
                Swap(left++, right--);
            }
            else
            {
                if (Asserts.Enabled && !(left == bucketFrom))
                    throw new InvalidOperationException("left==bucketFrom");
                if (Asserts.Enabled && !(right == bucketTo - 1))
                    throw new InvalidOperationException("right==bucketTo-1");
                break;
            }
        }
    }
}
