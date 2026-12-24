namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="Sorter"/> implementation based on a variant of the quicksort algorithm called <see href="http://en.wikipedia.org/wiki/Introsort">introsort</see>: when the recursion level exceeds the
/// log of the length of the array to sort, it falls back to heapsort. This prevents quicksort from
/// running into its worst-case quadratic runtime. Selects the pivot using Tukey's ninther
/// median-of-medians, and partitions using Bentley-McIlroy 3-way partitioning. Small ranges are
/// sorted with insertion sort.
/// </para>
/// <para>
/// This algorithm is <b>NOT</b> stable. It's fast on most data shapes, especially with low
/// cardinality. If the data to sort is known to be strictly ascending or descending, prefer <see cref="TimSorter"/>.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class IntroSorter : Sorter
{
    /// <summary>
    /// Below this size threshold, the partition selection is simplified to a single median.
    /// </summary>
    internal static readonly int SINGLE_MEDIAN_THRESHOLD = 40;
    /// <summary>
    /// Create a new <see cref="IntroSorter"/>.
    /// </summary>
    public IntroSorter()
    {
    }

    public override void Sort(int from, int to)
    {
        CheckRange(from, to);
        Sort(from, to, 2 * MathUtil.Log(to - from, 2));
    }

    /// <summary>
    /// <para>
    /// Sorts between from (inclusive) and to (exclusive) with intro sort.
    /// </para>
    /// <para>
    /// Sorts small ranges with insertion sort. Fallbacks to heap sort to avoid quadratic worst
    /// case. Selects the pivot with medians and partitions with the Bentley-McIlroy fast 3-ways
    /// algorithm (Engineering a Sort Function, Bentley-McIlroy).
    /// </para>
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

    protected abstract override void SetPivot(int i);
    protected abstract override int ComparePivot(int j);
    protected override int Compare(int i, int j)
    {
        SetPivot(i);
        return ComparePivot(j);
    }
}
