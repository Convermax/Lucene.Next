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

namespace Lucene.Search;
public class TestMultiset : LuceneTestCase
{
    public virtual void TestDuplicatesMatter()
    {
        Multiset<int> s1 = new Multiset();
        Multiset<int> s2 = new Multiset();
        AssertEquals(s1.Count, s2.Count);
        AssertEquals(s1, s2);
        AssertTrue(s1.Add(42));
        AssertTrue(s2.Add(42));
        AssertEquals(s1, s2);
        s2.Add(42);
        AssertFalse(s1.Equals(s2));
        s1.Add(43);
        s1.Add(43);
        s2.Add(43);
        AssertEquals(s1.Count, s2.Count);
        AssertFalse(s1.Equals(s2));
    }

    private static Dictionary<T, int> ToCountMap<T>(Multiset<T> set)
        where T: class
    {
        Dictionary<T, int> map = new Dictionary<T, int>();
        int recomputedSize = 0;
        foreach (T element in set)
        {
            Add(map, element);
            recomputedSize += 1;
        }

        AssertEquals(set.ToString(), recomputedSize, set.Count);
        return map;
    }

    private static void Add<T>(Dictionary<T, int> map, T element)
    {
        map.Put(element, map.GetOrDefault(element, 0) + 1);
    }

    private static void Remove<T>(Dictionary<T, int> map, T element)
    {
        int count = map[element];
        if (count == null)
        {
            return;
        }
        else if (count.IntValue() == 1)
        {
            map.Remove(element);
        }
        else
        {
            map.Put(element, count - 1);
        }
    }

    public virtual void TestRandom()
    {
        Dictionary<int, int> reference = new Dictionary<int, int>();
        Multiset<int> multiset = new Multiset();
        int iters = AtLeast(100);
        for (int i = 0; i < iters; ++i)
        {
            int value = Random().NextInt(10);
            switch (Random().NextInt(10))
            {
                case 0:
                case 1:
                case 2:
                    Remove(reference, value);
                    multiset.Remove(value);
                    break;
                case 3:
                    reference.Clear();
                    multiset.Clear();
                    break;
                default:
                    Add(reference, value);
                    multiset.Add(value);
                    break;
            }

            AssertEquals(reference, ToCountMap(multiset));
        }
    }
}