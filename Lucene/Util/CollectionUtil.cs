namespace Lucene.Util;

/// <summary>
/// Methods for manipulating (sorting) and creating collections. Sort methods work directly on the
/// supplied lists and don't copy to/from arrays before/after. For medium size collections as used in
/// the Lucene indexer that is much more efficient.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class CollectionUtil
{
    // no instance
    private CollectionUtil()
    {
    }

    private sealed class ListIntroSorter<T> : IntroSorter
    {
        internal T pivot;
        internal readonly IList<T> list;
        internal readonly IComparer<T> comp;
        internal ListIntroSorter(IList<T> list, IComparer<T> comp) : base()
        {
            //if (!(list is RandomAccess))
            //    throw new ArgumentException("CollectionUtil can only sort random access lists in-place.");
            this.list = list;
            this.comp = comp;
        }

        protected override void SetPivot(int i)
        {
            pivot = list[i];
        }

        protected override void Swap(int i, int j)
        {
            Collections.Swap(list, i, j);
        }

        protected override int Compare(int i, int j)
        {
            return comp.Compare(list[i], list[j]);
        }

        protected override int ComparePivot(int j)
        {
            return comp.Compare(pivot, list[j]);
        }
    }

    private sealed class ListTimSorter<T> : TimSorter
    {
        internal readonly IList<T> list;
        internal readonly IComparer<T> comp;
        internal readonly T[] tmp;
        internal ListTimSorter(IList<T> list, IComparer<T> comp, int maxTempSlots) : base(maxTempSlots)
        {
            this.list = list;
            this.comp = comp;
            if (maxTempSlots > 0)
            {
                this.tmp = (T[])(new T[maxTempSlots]);
            }
            else
            {
                this.tmp = null;
            }
        }

        protected override void Swap(int i, int j)
        {
            Collections.Swap(list, i, j);
        }

        protected override void Copy(int src, int dest)
        {
            list[dest] = list[src];
        }

        protected override void Save(int i, int len)
        {
            for (int j = 0; j < len; ++j)
            {
                tmp[j] = list[i + j];
            }
        }

        protected override void Restore(int i, int j)
        {
            list[j] = tmp[i];
        }

        protected override int Compare(int i, int j)
        {
            return comp.Compare(list[i], list[j]);
        }

        protected override int CompareSaved(int i, int j)
        {
            return comp.Compare(tmp[i], list[j]);
        }
    }

    /// <summary>
    /// Sorts the given random access <see cref="IList{T}"/> using the <see cref="IComparer{T}"/>. The list must
    /// implement <c>RandomAccess</c>. This method uses the intro sort algorithm, but falls back to
    /// insertion sort for small lists.
    /// </summary>
    /// <exception cref="ArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <seealso cref="IntroSorter"/>
    public static void IntroSort<T>(IList<T> list, IComparer<T> comp)
    {
        int size = list.Count;
        if (size <= 1)
            return;
        new ListIntroSorter<T>(list, comp).Sort(0, size);
    }

    /// <summary>
    /// Sorts the given random access <see cref="IList{T}"/> in natural order. The list must implement <c>RandomAccess</c>. This method uses the intro sort algorithm, but falls back to insertion sort for
    /// small lists.
    /// </summary>
    /// <exception cref="ArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <seealso cref="IntroSorter"/>
    public static void IntroSort<T>(IList<T> list)
        where T : IComparable<T>
    {
        int size = list.Count;
        if (size <= 1)
            return;
        IntroSort(list, Comparator.NaturalOrder<T>());
    }

    // Tim sorts:
    /// <summary>
    /// Sorts the given random access <see cref="IList{T}"/> using the <see cref="IComparer{T}"/>. The list must
    /// implement <c>RandomAccess</c>. This method uses the Tim sort algorithm, but falls back to
    /// binary sort for small lists.
    /// </summary>
    /// <exception cref="ArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <seealso cref="TimSorter"/>
    public static void TimSort<T>(IList<T> list, IComparer<T> comp)
    {
        int size = list.Count;
        if (size <= 1)
            return;
        new ListTimSorter<T>(list, comp, list.Count / 64).Sort(0, size);
    }

    /// <summary>
    /// Sorts the given random access <see cref="IList{T}"/> in natural order. The list must implement <c>RandomAccess</c>. This method uses the Tim sort algorithm, but falls back to binary sort for small
    /// lists.
    /// </summary>
    /// <exception cref="ArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <seealso cref="TimSorter"/>
    public static void TimSort<T>(IList<T> list)
        where T : IComparable<T>
    {
        int size = list.Count;
        if (size <= 1)
            return;
        TimSort(list, Comparator.NaturalOrder<T>());
    }

    internal static Dictionary<T1, T2> NewHashMap<T1, T2>(int count)
    {
        return new Dictionary<T1, T2>(count);
    }
}
