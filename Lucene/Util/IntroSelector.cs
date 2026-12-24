namespace Lucene.Util;

/// <summary>
/// <para>
/// Adaptive selection algorithm based on the introspective quick select algorithm. The quick select
/// algorithm uses an interpolation variant of Tukey's ninther median-of-medians for pivot, and
/// Bentley-McIlroy 3-way partitioning. For the introspective protection, it shuffles the sub-range
/// if the max recursive depth is exceeded.
/// </para>
/// <para>
/// This selection algorithm is fast on most data shapes, especially on nearly sorted data, or
/// when k is close to the boundaries. It runs in linear time on average.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class IntroSelector : Selector
{
    private SplittableRandom random;
    public override void Select(int from, int to, int k)
    {
        CheckArgs(from, to, k);
        Select(from, to, k, 2 * MathUtil.Log(to - from, 2));
    }

    // Visible for testing.
    internal virtual void Select(int from, int to, int k, int maxDepth)
    {
        // This code is inspired from IntroSorter#sort, adapted to loop on a single partition.
        // For efficiency, we must enter the loop with at least 4 entries to be able to skip
        // some boundary tests during the 3-way partitioning.
        int size;
        while ((size = to - from) > 3)
        {
            if (--maxDepth == -1)
            {
                // Max recursion depth exceeded: shuffle (only once) and continue.
                Shuffle(from, to);
            }

            // Pivot selection based on medians.
            int last = to - 1;
            int mid = (from + last) >>> 1;
            int pivot;
            if (size <= IntroSorter.SINGLE_MEDIAN_THRESHOLD)
            {
                // Select the pivot with a single median around the middle element.
                // Do not take the median between [from, mid, last] because it hurts performance
                // if the order is descending in conjunction with the 3-way partitioning.
                int range = size >> 2;
                pivot = Median(mid - range, mid, mid + range);
            }
            else
            {
                // Select the pivot with a variant of the Tukey's ninther median of medians.
                // If k is close to the boundaries, select either the lowest or highest median (this variant
                // is inspired from the interpolation search).
                int range = size >> 3;
                int doubleRange = range << 1;
                int medianFirst = Median(from, from + range, from + doubleRange);
                int medianMiddle = Median(mid - range, mid, mid + range);
                int medianLast = Median(last - doubleRange, last - range, last);
                if (k - from < range)
                {
                    // k is close to 'from': select the lowest median.
                    pivot = Min(medianFirst, medianMiddle, medianLast);
                }
                else if (to - k <= range)
                {
                    // k is close to 'to': select the highest median.
                    pivot = Max(medianFirst, medianMiddle, medianLast);
                }
                else
                {
                    // Otherwise select the median of medians.
                    pivot = Median(medianFirst, medianMiddle, medianLast);
                }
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
            for (int l = from; l < p;)
            {
                Swap(l++, j--);
            }

            for (int l = last; l > q;)
            {
                Swap(l--, i++);
            }

            // Select the partition containing the k-th element.
            if (k <= j)
            {
                to = j + 1;
            }
            else if (k >= i)
            {
                from = i;
            }
            else
            {
                return;
            }
        }

        // Sort the final tiny range (3 entries or less) with a very specialized sort.
        switch (size)
        {
            case 2:
                if (Compare(from, from + 1) > 0)
                {
                    Swap(from, from + 1);
                }

                break;
            case 3:
                Sort3(from);
                break;
        }
    }

    /// <summary>
    /// Returns the index of the min element among three elements at provided indices.
    /// </summary>
    private int Min(int i, int j, int k)
    {
        if (Compare(i, j) <= 0)
        {
            return Compare(i, k) <= 0 ? i : k;
        }

        return Compare(j, k) <= 0 ? j : k;
    }

    /// <summary>
    /// Returns the index of the max element among three elements at provided indices.
    /// </summary>
    private int Max(int i, int j, int k)
    {
        if (Compare(i, j) <= 0)
        {
            return Compare(j, k) < 0 ? k : j;
        }

        return Compare(i, k) < 0 ? k : i;
    }

    /// <summary>
    /// Copy of <c>IntroSorter#median</c>.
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

    /// <summary>
    /// Sorts 3 entries starting at from (inclusive). This specialized method is more efficient than
    /// calling <see cref="Sorter.InsertionSort(int, int)"/>.
    /// </summary>
    private void Sort3(int from)
    {
        int mid = from + 1;
        int last = from + 2;
        if (Compare(from, mid) <= 0)
        {
            if (Compare(mid, last) > 0)
            {
                Swap(mid, last);
                if (Compare(from, mid) > 0)
                {
                    Swap(from, mid);
                }
            }
        }
        else if (Compare(mid, last) >= 0)
        {
            Swap(from, last);
        }
        else
        {
            Swap(from, mid);
            if (Compare(mid, last) > 0)
            {
                Swap(mid, last);
            }
        }
    }

    /// <summary>
    /// Shuffles the entries between from (inclusive) and to (exclusive) with Durstenfeld's algorithm.
    /// </summary>
    private void Shuffle(int from, int to)
    {
        if (this.random == null)
        {
            this.random = new SplittableRandom();
        }

        SplittableRandom random = this.random;
        for (int i = to - 1; i > from; i--)
        {
            Swap(i, random.NextInt(from, i + 1));
        }
    }

    /// <summary>
    /// Save the value at slot <c>i</c> so that it can later be used as a pivot, see <see cref="ComparePivot(int)"/>.
    /// </summary>
    public abstract void SetPivot(int i);
    /// <summary>
    /// Compare the pivot with the slot at <c>j</c>, similarly to <see cref="Compare(int, int)">compare(i, j)</see>.
    /// </summary>
    public abstract int ComparePivot(int j);
    /// <summary>
    /// Compare entries found in slots <c>i</c> and <c>j</c>. The contract for the returned
    /// value is the same as <c>IComparer.Compare(object, object)</c>.
    /// </summary>
    protected virtual int Compare(int i, int j)
    {
        SetPivot(i);
        return ComparePivot(j);
    }
}
