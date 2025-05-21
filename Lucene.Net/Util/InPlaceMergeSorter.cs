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

namespace Org.Apache.Lucene.Util;
public abstract class InPlaceMergeSorter : Org.Apache.Lucene.Index.Sorter
{
    /// <summary>
    /// Create a new {@link InPlaceMergeSorter}
    /// </summary>
    public InPlaceMergeSorter()
    {
    }

    public virtual void Sort(int from, int to)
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