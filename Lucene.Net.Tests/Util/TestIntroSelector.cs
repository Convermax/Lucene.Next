using Org.Apache.Lucene.Tests.Util;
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
public class TestIntroSelector : LuceneTestCase
{
    public virtual void TestSelect()
    {
        Random random = Random();
        for (int iter = 0; iter < 100; ++iter)
        {
            DoTestSelect(random);
        }
    }

    private void DoTestSelect(Random random)
    {
        int from = random.NextInt(5);
        int to = from + TestUtil.NextInt(random, 1, 10000);
        int max = random.NextBoolean() ? random.NextInt(100) : random.NextInt(100000);
        int[] arr = new int[to + random.NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            arr[i] = TestUtil.NextInt(random, 0, max);
        }

        int k = TestUtil.NextInt(random, from, to - 1);
        int[] expected = arr.Clone();
        DummyArrays.Sort(expected, from, to);
        int[] actual = arr.Clone();
        IntroSelector selector = new AnonymousIntroSelector(actual);
        if (random.NextBoolean())
        {
            selector.Select(from, to, k);
        }
        else
        {
            selector.Select(from, to, k, random.NextInt(3));
        }

        AssertEquals(expected[k], actual[k]);
        for (int i = 0; i < actual.Length; ++i)
        {
            if (i < from || i >= to)
            {
                AssertSame(arr[i], actual[i]);
            }
            else if (i <= k)
            {
                AssertTrue(actual[i] <= actual[k]);
            }
            else
            {
                AssertTrue(actual[i] >= actual[k]);
            }
        }
    }

    private sealed class AnonymousIntroSelector : IntroSelector
    {
        internal int pivot;
        protected override void Swap(int i, int j)
        {
            ArrayUtil.Swap(actual, i, j);
        }

        protected override void SetPivot(int i)
        {
            pivot = actual[i];
        }

        protected override int ComparePivot(int j)
        {
            return pivot.CompareTo(actual[j]);
        }

        private readonly int[] actual;
        public AnonymousIntroSelector(int[] actual)
        {
            this.actual = actual;
        }
    }
}