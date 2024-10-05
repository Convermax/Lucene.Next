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
            if (!(list is RandomAccess))
                throw new ArgumentException("CollectionUtil can only sort random access lists in-place.");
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
            if (!(list is RandomAccess))
                throw new ArgumentException("CollectionUtil can only sort random access lists in-place.");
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
    /// Sorts the given random access {@link List} using the {@link Comparator}. The list must
    /// implement {@link RandomAccess}. This method uses the intro sort algorithm, but falls back to
    /// insertion sort for small lists.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <remarks>@seeIntroSorter</remarks>
    public static void IntroSort<T>(IList<T> list, IComparer<T> comp)
    {
        int size = list.Count;
        if (size <= 1)
            return;
        new ListIntroSorter<T>(list, comp).Sort(0, size);
    }

    /// <summary>
    /// Sorts the given random access {@link List} in natural order. The list must implement {@link
    /// RandomAccess}. This method uses the intro sort algorithm, but falls back to insertion sort for
    /// small lists.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <remarks>@seeIntroSorter</remarks>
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
    /// Sorts the given random access {@link List} using the {@link Comparator}. The list must
    /// implement {@link RandomAccess}. This method uses the Tim sort algorithm, but falls back to
    /// binary sort for small lists.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(IList<T> list, IComparer<T> comp)
    {
        int size = list.Count;
        if (size <= 1)
            return;
        new ListTimSorter<T>(list, comp, list.Count / 64).Sort(0, size);
    }

    /// <summary>
    /// Sorts the given random access {@link List} in natural order. The list must implement {@link
    /// RandomAccess}. This method uses the Tim sort algorithm, but falls back to binary sort for small
    /// lists.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if list is e.g. a linked list without random access.</exception>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(IList<T> list)
        where T : IComparable<T>
    {
        int size = list.Count;
        if (size <= 1)
            return;
        TimSort(list, Comparator.NaturalOrder<T>());
    }
}