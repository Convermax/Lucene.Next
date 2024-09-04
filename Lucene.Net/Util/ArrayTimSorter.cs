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
internal sealed class ArrayTimSorter<T> : TimSorter
{
    private readonly IComparer<T> comparator;
    private readonly T[] arr;
    private readonly T[] tmp;
    /// <summary>
    /// Create a new {@link ArrayTimSorter}.
    /// </summary>
    public ArrayTimSorter(T[] arr, IComparer<T> comparator, int maxTempSlots) : base(maxTempSlots)
    {
        this.arr = arr;
        this.comparator = comparator;
        if (maxTempSlots > 0)
        {
            T[] tmp = (T[])(new object[maxTempSlots]);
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