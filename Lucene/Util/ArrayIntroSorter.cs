namespace Lucene.Util;

internal sealed class ArrayIntroSorter<T> : IntroSorter
{
    private readonly T[] arr;
    private readonly IComparer<T> comparator;
    private T pivot;
    /// <summary>
    /// Create a new {@link ArrayIntroSorter}.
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
