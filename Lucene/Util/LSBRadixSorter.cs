using Lucene.Util.Packed;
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

namespace Lucene.Util;
public sealed class LSBRadixSorter
{
    private static readonly int INSERTION_SORT_THRESHOLD = 30;
    private static readonly int HISTOGRAM_SIZE = 256;
    private readonly int[] histogram = new int[HISTOGRAM_SIZE];
    private int[] buffer = new int[0];
    private static void BuildHistogram(int[] array, int len, int[] histogram, int shift)
    {
        for (int i = 0; i < len; ++i)
        {
            int b = (array[i] >>> shift) & 0xFF;
            histogram[b] += 1;
        }
    }

    private static void SumHistogram(int[] histogram)
    {
        int accum = 0;
        for (int i = 0; i < HISTOGRAM_SIZE; ++i)
        {
            int count = histogram[i];
            histogram[i] = accum;
            accum += count;
        }
    }

    private static void Reorder(int[] array, int len, int[] histogram, int shift, int[] dest)
    {
        for (int i = 0; i < len; ++i)
        {
            int v = array[i];
            int b = (v >>> shift) & 0xFF;
            dest[histogram[b]++] = v;
        }
    }

    private static bool Sort(int[] array, int len, int[] histogram, int shift, int[] dest)
    {
        DummyArrays.Fill(histogram, 0);
        BuildHistogram(array, len, histogram, shift);
        if (histogram[0] == len)
        {
            return false;
        }

        SumHistogram(histogram);
        Reorder(array, len, histogram, shift, dest);
        return true;
    }

    private static void InsertionSort(int[] array, int off, int len)
    {
        for (int i = off + 1, end = off + len; i < end; ++i)
        {
            for (int j = i; j > off; --j)
            {
                if (array[j - 1] > array[j])
                {
                    int tmp = array[j - 1];
                    array[j - 1] = array[j];
                    array[j] = tmp;
                }
                else
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Number of passes needed to sort values of {@code numBits} bits, 8 bits at a time.
    /// </summary>
    private static int NumPasses(int numBits)
    {
        return (numBits + 7) >>> 3;
    }

    /// <summary>
    /// Sort {@code array[0:len]} in place.
    /// </summary>
    /// <param name = "numBits">how many bits are required to store any of the values in {@code array[0:len]}.
    ///     Pass {@code 32} if unknown.</param>
    public void Sort(int numBits, int[] array, int len)
    {
        if (len < INSERTION_SORT_THRESHOLD)
        {
            InsertionSort(array, 0, len);
            return;
        }

        // The number of passes is proportional to the number of bits of the values. Values are often
        // clustered in a small part of their range, e.g. doc IDs that match a range query on a
        // timestamp in a segment whose documents were indexed in timestamp order, or in a sorted
        // index. So we sort differences with the minimum value if this saves passes. Values that need
        // 32 bits are unsigned, so this only applies when numBits < 32.
        if (numBits < 32)
        {
            int numPasses = NumPasses(numBits);
            int min = array[0];
            int max = array[0];
            // The range of values can only grow as we look at more values, so stop as soon as we know
            // that sorting differences would not save passes. This way values that span most of their
            // range only pay for looking at the first few of them.
            for (int from = 1; from < len && NumPasses(PackedInts.BitsRequired(max - min)) < numPasses;)
            {
                int to = Math.Min(len, from + 64);
                for (; from < to; ++from)
                {
                    int v = array[from];
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }
            }

            int numDeltaBits = PackedInts.BitsRequired(max - min);
            if (NumPasses(numDeltaBits) < numPasses)
            {
                // Subtracting and adding back the minimum in separate loops is cheaper than applying it
                // when computing buckets in every pass.
                for (int i = 0; i < len; ++i)
                {
                    array[i] -= min;
                }

                RadixSort(numDeltaBits, array, len);
                for (int i = 0; i < len; ++i)
                {
                    array[i] += min;
                }

                return;
            }
        }

        RadixSort(numBits, array, len);
    }

    private void RadixSort(int numBits, int[] array, int len)
    {

        buffer = ArrayUtil.GrowNoCopy(buffer, len);
        int[] arr = array;
        int[] buf = buffer;
        for (int shift = 0; shift < numBits; shift += 8)
        {
            if (Sort(arr, len, histogram, shift, buf))
            {
                // swap arrays
                int[] tmp = arr;
                arr = buf;
                buf = tmp;
            }
        }

        if (array == buf)
        {
            Array.Copy(arr, 0, array, 0, len);
        }
    }
}