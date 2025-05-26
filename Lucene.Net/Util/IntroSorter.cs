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

namespace Org.Apache.Lucene.Util;
public abstract class IntroSorter : Org.Apache.Lucene.Index.Sorter
{
    /// <summary>
    /// Below this size threshold, the partition selection is simplified to a single median.
    /// </summary>
    internal static readonly int SINGLE_MEDIAN_THRESHOLD = 40;
    /// <summary>
    /// Create a new {@link IntroSorter}.
    /// </summary>
    public IntroSorter()
    {
    }

    public virtual void Sort(int from, int to)
    {
        CheckRange(from, to);
        Sort(from, to, 2 * MathUtil.Log(to - from, 2));
    }

    /// <summary>
    /// Sorts between from (inclusive) and to (exclusive) with intro sort.
    /// 
    /// <p>Sorts small ranges with insertion sort. Fallbacks to heap sort to avoid quadratic worst
    /// case. Selects the pivot with medians and partitions with the Bentley-McIlroy fast 3-ways
    /// algorithm (Engineering a Sort Function, Bentley-McIlroy).
    /// </summary>
    internal virtual void Sort(int from, int to, int maxDepth)
    {
        // Sort small ranges with insertion sort.
        int size;
        while ((size = to - from) > INSERTION_SORT_THRESHOLD)
        {
            if (--maxDepth < 0)
            {
                // Max recursion depth exceeded: fallback to heap sort.
                HeapSort(from, to);
                return;
            }

            // Pivot selection based on medians.
            int last = to - 1;
            int mid = (from + last) >>> 1;
            int pivot;
            if (size <= SINGLE_MEDIAN_THRESHOLD)
            {
                // Select the pivot with a single median around the middle element.
                // Do not take the median between [from, mid, last] because it hurts performance
                // if the order is descending in conjunction with the 3-way partitioning.
                int range = size >> 2;
                pivot = Median(mid - range, mid, mid + range);
            }
            else
            {
                // Select the pivot with the Tukey's ninther median of medians.
                int range = size >> 3;
                int doubleRange = range << 1;
                int medianFirst = Median(from, from + range, from + doubleRange);
                int medianMiddle = Median(mid - range, mid, mid + range);
                int medianLast = Median(last - doubleRange, last - range, last);
                pivot = Median(medianFirst, medianMiddle, medianLast);
            }

            // Bentley-McIlroy 3-way partitioning.
            SetPivot(pivot);
            Swap(from, pivot);
            int i = from;
            int j = to;
            int p = from + 1;
            int q = last;
            while (true)
            {
                int leftCmp, rightCmp;
                while ((leftCmp = ComparePivot(++i)) > 0)
                {
                }

                while ((rightCmp = ComparePivot(--j)) < 0)
                {
                }

                if (i >= j)
                {
                    if (i == j && rightCmp == 0)
                    {
                        Swap(i, p);
                    }

                    break;
                }

                Swap(i, j);
                if (rightCmp == 0)
                {
                    Swap(i, p++);
                }

                if (leftCmp == 0)
                {
                    Swap(j, q--);
                }
            }

            i = j + 1;
            for (int k = from; k < p;)
            {
                Swap(k++, j--);
            }

            for (int k = last; k > q;)
            {
                Swap(k--, i++);
            }

            // Recursion on the smallest partition. Replace the tail recursion by a loop.
            if (j - from < last - i)
            {
                Sort(from, j + 1, maxDepth);
                from = i;
            }
            else
            {
                Sort(i, to, maxDepth);
                to = j + 1;
            }
        }

        InsertionSort(from, to);
    }

    /// <summary>
    /// Returns the index of the median element among three elements at provided indices.
    /// </summary>
    private int Median(int i, int j, int k)
    {
        if (Compare(i, j) < 0)
        {
            if (Compare(j, k) <= 0)
            {
                return j;
            }

            return Compare(i, k) < 0 ? k : i;
        }

        if (Compare(j, k) >= 0)
        {
            return j;
        }

        return Compare(i, k) < 0 ? i : k;
    }

    protected abstract virtual void SetPivot(int i);
    protected abstract virtual int ComparePivot(int j);
    protected virtual int Compare(int i, int j)
    {
        SetPivot(i);
        return ComparePivot(j);
    }
}