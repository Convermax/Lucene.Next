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
public abstract class Sorter: IComparer<int>
{
    internal static readonly int BINARY_SORT_THRESHOLD = 20;
    /// <summary>
    /// Below this size threshold, the sub-range is sorted using Insertion sort.
    /// </summary>
    internal static readonly int INSERTION_SORT_THRESHOLD = 16;
    /// <summary>
    /// Sole constructor, used for inheritance.
    /// </summary>
    protected Sorter()
    {
    }

    /// <summary>
    /// Compare entries found in slots <code>i</code> and <code>j</code>. The contract for the returned
    /// value is the same as {@link Comparator#compare(Object, Object)}.
    /// </summary>
    protected abstract int Compare(int i, int j);
    /// <summary>
    /// Swap values at slots <code>i</code> and <code>j</code>.
    /// </summary>
    protected abstract void Swap(int i, int j);
    private int pivotIndex;
    /// <summary>
    /// Save the value at slot <code>i</code> so that it can later be used as a pivot, see {@link
    /// #comparePivot(int)}.
    /// </summary>
    protected virtual void SetPivot(int i)
    {
        pivotIndex = i;
    }

    /// <summary>
    /// Compare the pivot with the slot at <code>j</code>, similarly to {@link #compare(int, int)
    /// compare(i, j)}.
    /// </summary>
    protected virtual int ComparePivot(int j)
    {
        return Compare(pivotIndex, j);
    }

    /// <summary>
    /// Sort the slice which starts at <code>from</code> (inclusive) and ends at <code>to</code>
    /// (exclusive).
    /// </summary>
    public abstract void Sort(int from, int to);
    internal virtual void CheckRange(int from, int to)
    {
        if (to < from)
        {
            throw new ArgumentException("'to' must be >= 'from', got from=" + from + " and to=" + to);
        }
    }

    internal virtual void MergeInPlace(int from, int mid, int to)
    {
        if (from == mid || mid == to || Compare(mid - 1, mid) <= 0)
        {
            return;
        }
        else if (to - from == 2)
        {
            Swap(mid - 1, mid);
            return;
        }

        while (Compare(from, mid) <= 0)
        {
            ++from;
        }

        while (Compare(mid - 1, to - 1) <= 0)
        {
            --to;
        }

        int first_cut, second_cut;
        int len11, len22;
        if (mid - from > to - mid)
        {
            len11 = (mid - from) >>> 1;
            first_cut = from + len11;
            second_cut = Lower(mid, to, first_cut);
            len22 = second_cut - mid;
        }
        else
        {
            len22 = (to - mid) >>> 1;
            second_cut = mid + len22;
            first_cut = Upper(from, mid, second_cut);
            len11 = first_cut - from;
        }

        Rotate(first_cut, mid, second_cut);
        int new_mid = first_cut + len22;
        MergeInPlace(from, first_cut, new_mid);
        MergeInPlace(new_mid, second_cut, to);
    }

    internal virtual int Lower(int from, int to, int val)
    {
        int len = to - from;
        while (len > 0)
        {
            int half = len >>> 1;
            int mid = from + half;
            if (Compare(mid, val) < 0)
            {
                from = mid + 1;
                len = len - half - 1;
            }
            else
            {
                len = half;
            }
        }

        return from;
    }

    internal virtual int Upper(int from, int to, int val)
    {
        int len = to - from;
        while (len > 0)
        {
            int half = len >>> 1;
            int mid = from + half;
            if (Compare(val, mid) < 0)
            {
                len = half;
            }
            else
            {
                from = mid + 1;
                len = len - half - 1;
            }
        }

        return from;
    }

    // faster than lower when val is at the end of [from:to[
    internal virtual int Lower2(int from, int to, int val)
    {
        int f = to - 1, t = to;
        while (f > from)
        {
            if (Compare(f, val) < 0)
            {
                return Lower(f, t, val);
            }

            int delta = t - f;
            t = f;
            f -= delta << 1;
        }

        return Lower(from, t, val);
    }

    // faster than upper when val is at the beginning of [from:to[
    internal virtual int Upper2(int from, int to, int val)
    {
        int f = from, t = f + 1;
        while (t < to)
        {
            if (Compare(t, val) > 0)
            {
                return Upper(f, t, val);
            }

            int delta = t - f;
            f = t;
            t += delta << 1;
        }

        return Upper(f, to, val);
    }

    internal void Reverse(int from, int to)
    {
        for (--to; from < to; ++from, --to)
        {
            Swap(from, to);
        }
    }

    internal void Rotate(int lo, int mid, int hi)
    {
        if (!(lo <= mid && mid <= hi))
            Debug.Fail("lo<=mid&&mid<=hi");
        if (lo == mid || mid == hi)
        {
            return;
        }

        DoRotate(lo, mid, hi);
    }

    internal virtual void DoRotate(int lo, int mid, int hi)
    {
        if (mid - lo == hi - mid)
        {
            // happens rarely but saves n/2 swaps
            while (mid < hi)
            {
                Swap(lo++, mid++);
            }
        }
        else
        {
            Reverse(lo, mid);
            Reverse(mid, hi);
            Reverse(lo, hi);
        }
    }

    /// <summary>
    /// A binary sort implementation. This performs {@code O(n*log(n))} comparisons and {@code O(n^2)}
    /// swaps. It is typically used by more sophisticated implementations as a fall-back when the
    /// number of items to sort has become less than {@value #BINARY_SORT_THRESHOLD}. This algorithm is
    /// stable.
    /// </summary>
    internal virtual void BinarySort(int from, int to)
    {
        BinarySort(from, to, from + 1);
    }

    internal virtual void BinarySort(int from, int to, int i)
    {
        for (; i < to; ++i)
        {
            SetPivot(i);
            int l = from;
            int h = i - 1;
            while (l <= h)
            {
                int mid = (l + h) >>> 1;
                int cmp = ComparePivot(mid);
                if (cmp < 0)
                {
                    h = mid - 1;
                }
                else
                {
                    l = mid + 1;
                }
            }

            for (int j = i; j > l; --j)
            {
                Swap(j - 1, j);
            }
        }
    }

    /// <summary>
    /// Sorts between from (inclusive) and to (exclusive) with insertion sort. Runs in {@code O(n^2)}.
    /// It is typically used by more sophisticated implementations as a fall-back when the number of
    /// items to sort becomes less than {@value #INSERTION_SORT_THRESHOLD}. This algorithm is stable.
    /// </summary>
    internal virtual void InsertionSort(int from, int to)
    {
        for (int i = from + 1; i < to;)
        {
            int current = i++;
            int previous;
            while (Compare((previous = current - 1), current) > 0)
            {
                Swap(previous, current);
                if (previous == from)
                {
                    break;
                }

                current = previous;
            }
        }
    }

    /// <summary>
    /// Use heap sort to sort items between {@code from} inclusive and {@code to} exclusive. This runs
    /// in {@code O(n*log(n))} and is used as a fall-back by {@link IntroSorter}. This algorithm is NOT
    /// stable.
    /// </summary>
    internal virtual void HeapSort(int from, int to)
    {
        if (to - from <= 1)
        {
            return;
        }

        Heapify(from, to);
        for (int end = to - 1; end > from; --end)
        {
            Swap(from, end);
            SiftDown(from, from, end);
        }
    }

    internal virtual void Heapify(int from, int to)
    {
        for (int i = HeapParent(from, to - 1); i >= from; --i)
        {
            SiftDown(i, from, to);
        }
    }

    internal virtual void SiftDown(int i, int from, int to)
    {
        for (int leftChild = HeapChild(from, i); leftChild < to; leftChild = HeapChild(from, i))
        {
            int rightChild = leftChild + 1;
            if (Compare(i, leftChild) < 0)
            {
                if (rightChild < to && Compare(leftChild, rightChild) < 0)
                {
                    Swap(i, rightChild);
                    i = rightChild;
                }
                else
                {
                    Swap(i, leftChild);
                    i = leftChild;
                }
            }
            else if (rightChild < to && Compare(i, rightChild) < 0)
            {
                Swap(i, rightChild);
                i = rightChild;
            }
            else
            {
                break;
            }
        }
    }

    internal static int HeapParent(int from, int i)
    {
        return ((i - 1 - from) >>> 1) + from;
    }

    internal static int HeapChild(int from, int i)
    {
        return ((i - from) << 1) + 1 + from;
    }

    int IComparer<int>.Compare(int x, int y)
    {
        return Compare(x, y);
    }
}