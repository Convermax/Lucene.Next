namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="Sorter"/> implementation based on the merge-sort algorithm that merges in place (no extra
/// memory will be allocated). Small arrays are sorted with binary sort.
/// </para>
/// <para>
/// This algorithm is stable. It's especially suited to sorting small lists where we'd rather
/// optimize for avoiding allocating memory for this task. It performs well on lists that are already
/// sorted.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class InPlaceMergeSorter : Sorter
{
    /// <summary>
    /// Create a new <see cref="InPlaceMergeSorter"/>
    /// </summary>
    public InPlaceMergeSorter()
    {
    }

    public override void Sort(int from, int to)
    {
        CheckRange(from, to);
        MergeSort(from, to);
    }

    internal virtual void MergeSort(int from, int to)
    {
        if (to - from < BINARY_SORT_THRESHOLD)
        {
            BinarySort(from, to);
        }
        else
        {
            int mid = (from + to) >>> 1;
            MergeSort(from, mid);
            MergeSort(mid, to);
            MergeInPlace(from, mid, to);
        }
    }
}
