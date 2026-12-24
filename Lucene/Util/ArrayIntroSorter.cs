namespace Lucene.Util;

/// <summary>
/// An <see cref="IntroSorter"/> for object arrays.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class ArrayIntroSorter<T> : IntroSorter
{
    private readonly T[] arr;
    private readonly IComparer<T> comparator;
    private T pivot;
    /// <summary>
    /// Create a new <see cref="ArrayIntroSorter{T}"/>.
    /// </summary>
    public ArrayIntroSorter(T[] arr, IComparer<T> comparator)
    {
        this.arr = arr;
        this.comparator = comparator;
        pivot = default;
    }

    protected override int Compare(int i, int j)
    {
        return comparator.Compare(arr[i], arr[j]);
    }

    protected override void Swap(int i, int j)
    {
        ArrayUtil.Swap(arr, i, j);
    }

    protected override void SetPivot(int i)
    {
        pivot = arr[i];
    }

    protected override int ComparePivot(int i)
    {
        return comparator.Compare(pivot, arr[i]);
    }
}
