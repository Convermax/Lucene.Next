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
public class TestMergedIterator : LuceneTestCase
{
    private static readonly int VALS_TO_MERGE = 15000;
    public virtual void TestMergeEmpty()
    {
        IPeekableEnumerator<int> merged = new MergedIterator<int>();
        AssertFalse(merged.HasNext());
        merged = new MergedIterator<int>(new List<int>().GetEnumerator().AsPeekable());
        AssertFalse(merged.HasNext());
        IPeekableEnumerator<int>[] itrs = new IPeekableEnumerator<int>[Random().NextInt(100)];
        for (int i = 0; i < itrs.Length; i++)
        {
            itrs[i] = new List<int>().GetEnumerator().AsPeekable();
        }

        merged = new MergedIterator<int>(itrs);
        AssertFalse(merged.HasNext());
    }

    public virtual void TestNoDupsRemoveDups()
    {
        TestCase(1, 1, true);
    }

    public virtual void TestOffItrDupsRemoveDups()
    {
        TestCase(3, 1, true);
    }

    public virtual void TestOnItrDupsRemoveDups()
    {
        TestCase(1, 3, true);
    }

    public virtual void TestOnItrRandomDupsRemoveDups()
    {
        TestCase(1, -3, true);
    }

    public virtual void TestBothDupsRemoveDups()
    {
        TestCase(3, 3, true);
    }

    public virtual void TestBothDupsWithRandomDupsRemoveDups()
    {
        TestCase(3, -3, true);
    }

    public virtual void TestNoDupsKeepDups()
    {
        TestCase(1, 1, false);
    }

    public virtual void TestOffItrDupsKeepDups()
    {
        TestCase(3, 1, false);
    }

    public virtual void TestOnItrDupsKeepDups()
    {
        TestCase(1, 3, false);
    }

    public virtual void TestOnItrRandomDupsKeepDups()
    {
        TestCase(1, -3, false);
    }

    public virtual void TestBothDupsKeepDups()
    {
        TestCase(3, 3, false);
    }

    public virtual void TestBothDupsWithRandomDupsKeepDups()
    {
        TestCase(3, -3, false);
    }

    private void TestCase(int itrsWithVal, int specifiedValsOnItr, bool removeDups)
    {
        // Build a random number of lists
        IList<int> expected = new List<int>();
        Random random = new Random(Random().NextInt());
        int numLists = itrsWithVal + random.NextInt(1000 - itrsWithVal);
        IList<int>[] lists = new IList<int>[numLists];
        for (int i = 0; i < numLists; i++)
        {
            lists[i] = new List<int>();
        }

        int start = random.NextInt(1000000);
        int end = start + VALS_TO_MERGE / itrsWithVal / Math.Abs(specifiedValsOnItr);
        for (int i = start; i < end; i++)
        {
            int maxList = lists.Length;
            int maxValsOnItr = 0;
            int sumValsOnItr = 0;
            for (int itrWithVal = 0; itrWithVal < itrsWithVal; itrWithVal++)
            {
                int list = random.NextInt(maxList);
                int valsOnItr = specifiedValsOnItr < 0 ? (1 + random.NextInt(-specifiedValsOnItr)) : specifiedValsOnItr;
                maxValsOnItr = Math.Max(maxValsOnItr, valsOnItr);
                sumValsOnItr += valsOnItr;
                for (int valOnItr = 0; valOnItr < valsOnItr; valOnItr++)
                {
                    lists[list].Add(i);
                }

                maxList = maxList - 1;
                ArrayUtil.Swap(lists, list, maxList);
            }

            int maxCount = removeDups ? maxValsOnItr : sumValsOnItr;
            for (int count = 0; count < maxCount; count++)
            {
                expected.Add(i);
            }
        }

        // Now check that they get merged cleanly
        IPeekableEnumerator<int>[] itrs = new IPeekableEnumerator<int>[numLists];
        for (int i = 0; i < numLists; i++)
        {
            itrs[i] = lists[i].GetEnumerator().AsPeekable();
        }

        MergedIterator<int> mergedItr = new MergedIterator<int>(removeDups, itrs);
        IEnumerator<int> expectedItr = expected.GetEnumerator();
        while (expectedItr.MoveNext())
        {
            AssertTrue(mergedItr.HasNext());
            AssertEquals(expectedItr.Current, mergedItr.Next());
        }

        AssertFalse(mergedItr.HasNext());
    }
}

internal class RepeatAttribute : System.Attribute
{
    public RepeatAttribute(int iterations)
    {
        Iterations = iterations;
    }

    public int Iterations { get; }
}