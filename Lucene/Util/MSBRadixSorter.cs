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
using System.Globalization;

namespace Lucene.Util;
public abstract class MSBRadixSorter : Lucene.Util.Sorter
{
    // after that many levels of recursion we fall back to introsort anyway
    // this is used as a protection against the fact that radix sort performs
    // worse when there are long common prefixes (probably because of cache
    // locality)
    protected static readonly int LEVEL_THRESHOLD = 8;
    // size of histograms: 256 + 1 to indicate that the string is finished
    protected static readonly int HISTOGRAM_SIZE = 257;
    // buckets below this size will be sorted with fallback sorter
    protected static readonly int LENGTH_THRESHOLD = 100;
    // we store one histogram per recursion level
    private readonly int[][] histograms = new int[LEVEL_THRESHOLD][];
    private readonly int[] endOffsets = new int[HISTOGRAM_SIZE];
    private readonly int[] commonPrefix;
    protected readonly int maxLength;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "maxLength">the maximum length of keys, pass {@link Integer#MAX_VALUE} if unknown.</param>
    protected MSBRadixSorter(int maxLength)
    {
        this.maxLength = maxLength;
        this.commonPrefix = new int[Math.Min(24, maxLength)];
    }

    /// <summary>
    /// Return the k-th byte of the entry at index {@code i}, or {@code -1} if its length is less than
    /// or equal to {@code k}. This may only be called with a value of {@code i} between {@code 0}
    /// included and {@code maxLength} excluded.
    /// </summary>
    protected abstract int ByteAt(int i, int k);
    /// <summary>
    /// Get a fall-back sorter which may assume that the first k bytes of all compared strings are
    /// equal.
    /// </summary>
    protected virtual Lucene.Util.Sorter GetFallbackSorter(int k)
    {
        return new AnonymousIntroSorter(this, k);
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        protected override void Swap(int i, int j)
        {
            this.pclass.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            for (int o = k; o < this.pclass.maxLength; ++o)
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

        protected override void SetPivot(int i)
        {
            pivot.SetLength(0);
            for (int o = k; o < this.pclass.maxLength; ++o)
            {
                int b = this.pclass.ByteAt(i, o);
                if (b == -1)
                {
                    break;
                }

                pivot.Append((byte)(b));
            }
        }

        protected override int ComparePivot(int j)
        {
            for (int o = 0; o < pivot.Length(); ++o)
            {
                int b1 = pivot.ByteAt(o) & 0xff;
                int b2 = this.pclass.ByteAt(j, k + o);
                if (b1 != b2)
                {
                    return b1 - b2;
                }
            }

            if (k + pivot.Length() == this.pclass.maxLength)
            {
                return 0;
            }

            return -1 - this.pclass.ByteAt(j, k + pivot.Length());
        }

        private readonly BytesRefBuilder pivot = new BytesRefBuilder();
        private readonly MSBRadixSorter pclass;
        private readonly int k;
        public AnonymousIntroSorter(MSBRadixSorter pclass, int k)
        {
            this.pclass = pclass;
            this.k = k;
        }
    }

    protected override int Compare(int i, int j)
    {
        throw new NotSupportedException("unused: not a comparison-based sort");
    }

    public override void Sort(int from, int to)
    {
        CheckRange(from, to);
        Sort(from, to, 0, 0);
    }

    protected virtual void Sort(int from, int to, int k, int l)
    {
        if (ShouldFallback(from, to, l))
        {
            GetFallbackSorter(k).Sort(from, to);
        }
        else
        {
            RadixSort(from, to, k, l);
        }
    }

    protected virtual bool ShouldFallback(int from, int to, int l)
    {
        return to - from <= LENGTH_THRESHOLD || l >= LEVEL_THRESHOLD;
    }

    /// <summary>
    /// </summary>
    /// <param name = "k">the character number to compare</param>
    /// <param name = "l">the level of recursion</param>
    private void RadixSort(int from, int to, int k, int l)
    {
        int[] histogram = histograms[l];
        if (histogram == null)
        {
            histogram = histograms[l] = new int[HISTOGRAM_SIZE];
        }
        else
        {
            DummyArrays.Fill(histogram, 0);
        }

        int commonPrefixLength = ComputeCommonPrefixLengthAndBuildHistogram(from, to, k, histogram);
        if (commonPrefixLength > 0)
        {
            // if there are no more chars to compare or if all entries fell into the
            // first bucket (which means strings are shorter than k) then we are done
            // otherwise recurse
            if (k + commonPrefixLength < maxLength && histogram[0] < to - from)
            {
                RadixSort(from, to, k + commonPrefixLength, l);
            }

            return;
        }

        if (Asserts.Enabled && !(AssertHistogram(commonPrefixLength, histogram)))
            throw new InvalidOperationException("AssertHistogram(commonPrefixLength,histogram)");
        int[] startOffsets = histogram;
        int[] endOffsets = this.endOffsets;
        SumHistogram(histogram, endOffsets);
        Reorder(from, to, startOffsets, endOffsets, k);
        endOffsets = startOffsets;
        if (k + 1 < maxLength)
        {
            // recurse on all but the first bucket since all keys are equals in this
            // bucket (we already compared all bytes)
            for (int prev = endOffsets[0], i = 1; i < HISTOGRAM_SIZE; ++i)
            {
                int h = endOffsets[i];
                int bucketLen = h - prev;
                if (bucketLen > 1)
                {
                    Sort(from + prev, from + h, k + 1, l + 1);
                }

                prev = h;
            }
        }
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
                throw new InvalidOperationException(Convert.ToString(commonPrefixLength, CultureInfo.InvariantCulture));
        }

        return true;
    }

    /// <summary>
    /// Return a number for the k-th character between 0 and {@link #HISTOGRAM_SIZE}.
    /// </summary>
    protected virtual int GetBucket(int i, int k)
    {
        return ByteAt(i, k) + 1;
    }

    /// <summary>
    /// Build a histogram of the number of values per {@link #getBucket(int, int) bucket} and return a
    /// common prefix length for all visited values.
    /// </summary>
    /// <remarks>@see#buildHistogram</remarks>
     // This method, and its namesakes, have been manually split to work around a JVM crash.
    // See https://github.com/apache/lucene/issues/12898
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
            BuildHistogram(commonPrefix[0] + 1, i - from, i, to, k, histogram);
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
    /// Build an histogram of the k-th characters of values occurring between offsets {@code from} and
    /// {@code to}, using {@link #getBucket}.
    /// </summary>
    protected virtual void BuildHistogram(int prefixCommonBucket, int prefixCommonLen, int from, int to, int k, int[] histogram)
    {
        histogram[prefixCommonBucket] = prefixCommonLen;
        for (int i = from; i < to; ++i)
        {
            histogram[GetBucket(i, k)]++;
        }
    }

    /// <summary>
    /// Accumulate values of the histogram so that it does not store counts but start offsets. {@code
    /// endOffsets} will store the end offsets.
    /// </summary>
    private static void SumHistogram(int[] histogram, int[] endOffsets)
    {
        int accum = 0;
        for (int i = 0; i < HISTOGRAM_SIZE; ++i)
        {
            int count = histogram[i];
            histogram[i] = accum;
            accum += count;
            endOffsets[i] = accum;
        }
    }

    /// <summary>
    /// Reorder based on start/end offsets for each bucket. When this method returns, startOffsets and
    /// endOffsets are equal.
    /// </summary>
    /// <param name = "startOffsets">start offsets per bucket</param>
    /// <param name = "endOffsets">end offsets per bucket</param>
    protected virtual void Reorder(int from, int to, int[] startOffsets, int[] endOffsets, int k)
    {
        // reorder in place, like the dutch flag problem
        for (int i = 0; i < HISTOGRAM_SIZE; ++i)
        {
            int limit = endOffsets[i];
            for (int h1 = startOffsets[i]; h1 < limit; h1 = startOffsets[i])
            {
                int b = GetBucket(from + h1, k);
                int h2 = startOffsets[b]++;
                Swap(from + h1, from + h2);
            }
        }
    }
}