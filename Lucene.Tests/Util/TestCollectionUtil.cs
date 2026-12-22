using Lucene.Tests.Util;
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
public class TestCollectionUtil : LuceneTestCase
{
    private IList<int> CreateRandomList(int maxSize)
    {
        Random rnd = Random();
        int[] a = new int[rnd.NextInt(maxSize) + 1];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = rnd.NextInt(a.Length);
        }

        return DummyArrays.AsList(a);
    }

    public virtual void TestIntroSort()
    {
        for (int i = 0, c = AtLeast(100); i < c; i++)
        {
            IList<int> list1 = CreateRandomList(2000), list2 = new List<int>(list1);
            CollectionUtil.IntroSort(list1);
            Collections.Sort(list2);
            AssertEquals(list2, list1);
            list1 = CreateRandomList(2000);
            list2 = new List<int>(list1);
            CollectionUtil.IntroSort(list1, Collections.ReverseOrder<int>());
            Collections.Sort(list2, Collections.ReverseOrder<int>());
            AssertEquals(list2, list1);
            // reverse back, so we can test that completely backwards sorted array (worst case) is
            // working:
            CollectionUtil.IntroSort(list1);
            Collections.Sort(list2);
            AssertEquals(list2, list1);
        }
    }

    public virtual void TestTimSort()
    {
        for (int i = 0, c = AtLeast(100); i < c; i++)
        {
            IList<int> list1 = CreateRandomList(2000), list2 = new List<int>(list1);
            CollectionUtil.TimSort(list1);
            Collections.Sort(list2);
            AssertEquals(list2, list1);
            list1 = CreateRandomList(2000);
            list2 = new List<int>(list1);
            CollectionUtil.TimSort(list1, Collections.ReverseOrder<int>());
            Collections.Sort(list2, Collections.ReverseOrder<int>());
            AssertEquals(list2, list1);
            // reverse back, so we can test that completely backwards sorted array (worst case) is
            // working:
            CollectionUtil.TimSort(list1);
            Collections.Sort(list2);
            AssertEquals(list2, list1);
        }
    }

    public virtual void TestEmptyListSort()
    {
        // should produce no exceptions
        // LUCENE-2989
        IList<int> list = DummyArrays.AsList(new int[0]);
        CollectionUtil.IntroSort(list);
        CollectionUtil.TimSort(list);
        CollectionUtil.IntroSort(list, Collections.ReverseOrder<int>());
        CollectionUtil.TimSort(list, Collections.ReverseOrder<int>());
        // check that empty non-random access lists pass sorting without ex (as sorting is not needed)
        list = new List<int>();
        CollectionUtil.IntroSort(list);
        CollectionUtil.TimSort(list);
        CollectionUtil.IntroSort(list, Collections.ReverseOrder<int>());
        CollectionUtil.TimSort(list, Collections.ReverseOrder<int>());
    }

    public virtual void TestOneElementListSort()
    {
        // check that one-element non-random access lists pass sorting without ex (as sorting is not
        // needed)
        IList<int> list = new List<int>();
        list.Add(1);
        CollectionUtil.IntroSort(list);
        CollectionUtil.TimSort(list);
        CollectionUtil.IntroSort(list, Collections.ReverseOrder<int>());
        CollectionUtil.TimSort(list, Collections.ReverseOrder<int>());
    }
}