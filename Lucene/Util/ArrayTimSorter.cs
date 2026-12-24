namespace Lucene.Util;

/// <summary>
/// A <see cref="TimSorter"/> for object arrays.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class ArrayTimSorter<T> : TimSorter
{
    private readonly IComparer<T> comparator;
    private readonly T[] arr;
    private readonly T[] tmp;
    /// <summary>
    /// Create a new <see cref="Lucene.Util.ArrayTimSorter{T}"/>.
    /// </summary>
    public ArrayTimSorter(T[] arr, IComparer<T> comparator, int maxTempSlots) : base(maxTempSlots)
    {
        this.arr = arr;
        this.comparator = comparator;
        if (maxTempSlots > 0)
        {
            T[] tmp = (T[])(new T[maxTempSlots]);
            this.tmp = tmp;
        }
        else
        {
            this.tmp = null;
        }
    }

    protected override int Compare(int i, int j)
    {
        return comparator.Compare(arr[i], arr[j]);
    }

    protected override void Swap(int i, int j)
    {
        ArrayUtil.Swap(arr, i, j);
    }

    protected override void Copy(int src, int dest)
    {
        arr[dest] = arr[src];
    }

    protected override void Save(int start, int len)
    {
        Array.Copy(arr, start, tmp, 0, len);
    }

    protected override void Restore(int src, int dest)
    {
        arr[dest] = tmp[src];
    }

    protected override int CompareSaved(int i, int j)
    {
        return comparator.Compare(tmp[i], arr[j]);
    }
}
