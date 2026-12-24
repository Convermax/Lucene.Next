namespace Lucene.Util;

public abstract class InPlaceMergeSorter : Lucene.Util.Sorter
{
    /// <summary>
    /// Create a new {@link InPlaceMergeSorter}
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
