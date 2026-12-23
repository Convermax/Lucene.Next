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
//[RunWith(typeof(RandomizedRunner))]
public class TestInPlaceMergeSorter : BaseSortTestCase
{
    public TestInPlaceMergeSorter() : base(true)
    {
    }

    public override Lucene.Util.Sorter NewSorter(Entry[] arr)
    {
        return new AnonymousInPlaceMergeSorter(arr);
    }

    private sealed class AnonymousInPlaceMergeSorter(Entry[] arr) : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            return arr[i].CompareTo(arr[j]);
        }

        protected override void Swap(int i, int j)
        {
            ArrayUtil.Swap(arr, i, j);
        }
    }
}