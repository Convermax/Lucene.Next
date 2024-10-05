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
internal sealed class ArrayIntroSorter<T> : IntroSorter
    where T: class
{
    private readonly T[] arr;
    private readonly IComparer<T> comparator;
    private T pivot;
    /// <summary>
    /// Create a new {@link ArrayInPlaceMergeSorter}.
    /// </summary>
    public ArrayIntroSorter(T[] arr, IComparer<T> comparator)
    {
        this.arr = arr;
        this.comparator = comparator;
        pivot = null;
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