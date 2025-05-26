using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
using Org.Apache.Lucene.Util.Packed;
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
public class TestTimSorterWorstCase : LuceneTestCase
{
    public virtual void TestWorstCaseStackSize()
    {
        // we need large arrays to be able to reproduce this bug
        // but not so big we blow up available heap.
        int length;
        if (TEST_NIGHTLY)
        {
            length = RandomNumbers.RandomIntBetween(Random(), 140000000, 400000000);
        }
        else
        {
            length = RandomNumbers.RandomIntBetween(Random(), 140000000, 200000000);
        }

        PackedInts.Mutable arr = GenerateWorstCaseArray(length);
        new AnonymousTimSorter(0, arr).Sort(0, length);
    }

    private sealed class AnonymousTimSorter : TimSorter
    {
        protected void Swap(int i, int j)
        {
            long tmp = arr[i];
            arr[i] = arr[j];
            arr[j] = tmp;
        }

        protected int Compare(int i, int j)
        {
            return Long.Compare(arr[i], arr[j]);
        }

        protected override void Save(int i, int len)
        {
            throw new NotSupportedException();
        }

        protected override void Restore(int i, int j)
        {
            throw new NotSupportedException();
        }

        protected override void Copy(int src, int dest)
        {
            arr[dest] = arr[src];
        }

        protected override int CompareSaved(int i, int j)
        {
            throw new NotSupportedException();
        }

        private readonly int maxTempSlots;
        private readonly PackedInts.Mutable arr;
        public AnonymousTimSorter(int maxTempSlots, PackedInts.Mutable arr) : base(maxTempSlots)
        {
            this.arr = arr;
        }
    }

    /// <summary>
    /// Create an array for the given list of runs.
    /// </summary>
    private static PackedInts.Mutable CreateArray(int length, IList<int> runs)
    {
        PackedInts.Mutable array = PackedInts.GetMutable(length, 1, 0);
        int endRun = -1;
        foreach (long len in runs)
        {
            array[endRun += len] = 1;
        }

        array[length - 1] = 0;
        return array;
    }

    /// <summary>
    /// Create an array that triggers a worst-case sequence of run lens.
    /// </summary>
    public static PackedInts.Mutable GenerateWorstCaseArray(int length)
    {
        int minRun = TimSorter.MinRun(length);
        IList<int> runs = RunsWorstCase(length, minRun);
        return CreateArray(length, runs);
    }

    //
    // Code below is borrowed from
    // https://github.com/abstools/java-timsort-bug/blob/master/TestTimSort.java
    //
    /// <summary>
    /// Fills <code>runs</code> with a sequence of run lengths of the form<br>
    /// Y_n x_{n,1} x_{n,2} ... x_{n,l_n} <br>
    /// Y_{n-1} x_{n-1,1} x_{n-1,2} ... x_{n-1,l_{n-1}} <br>
    /// ... <br>
    /// Y_1 x_{1,1} x_{1,2} ... x_{1,l_1}<br>
    /// The Y_i's are chosen to satisfy the invariant throughout execution, but the x_{i,j}'s are
    /// merged (by <code>TimSort.mergeCollapse</code>) into an X_i that violates the invariant.
    /// </summary>
    private static IList<int> RunsWorstCase(int length, int minRun)
    {
        IList<int> runs = new LinkedList();
        int runningTotal = 0, Y = minRun + 4, X = minRun;
        while ((long)(runningTotal) + Y + X <= length)
        {
            runningTotal += X + Y;
            GenerateWrongElem(X, minRun, runs);
            runs.Add(0, Y);
            // X_{i+1} = Y_i + x_{i,1} + 1, since runs.get(1) = x_{i,1}
            X = Y + runs[1] + 1;
            // Y_{i+1} = X_{i+1} + Y_i + 1
            Y += X + 1;
        }

        if ((long)(runningTotal) + X <= length)
        {
            runningTotal += X;
            GenerateWrongElem(X, minRun, runs);
        }

        runs.Add(length - runningTotal);
        return runs;
    }

    /// <summary>
    /// Adds a sequence x_1, ..., x_n of run lengths to <code>runs</code> such that:<br>
    /// 1. X = x_1 + ... + x_n <br>
    /// 2. x_j >= minRun for all j <br>
    /// 3. x_1 + ... + x_{j-2} <x_j <x_1 + . . . + x_ { j-1 } for  all  j <br>
    /// These conditions guarantee that TimSort merges all x_j's one by one (resulting in X) using only
    /// merges on the second-to-last element.
    /// </summary>
    /// <param name = "X">The sum of the sequence that should be added to runs.</param>
    private static void GenerateWrongElem(int X, int minRun, IList<int> runs)
    {
        for (int newTotal; X >= 2 * minRun + 1; X = newTotal)
        {
            // Default strategy
            newTotal = X / 2 + 1;
            // Specialized strategies
            if (3 * minRun + 3 <= X && X <= 4 * minRun + 1)
            {
                // add x_1=MIN+1, x_2=MIN, x_3=X-newTotal  to runs
                newTotal = 2 * minRun + 1;
            }
            else if (5 * minRun + 5 <= X && X <= 6 * minRun + 5)
            {
                // add x_1=MIN+1, x_2=MIN, x_3=MIN+2, x_4=X-newTotal  to runs
                newTotal = 3 * minRun + 3;
            }
            else if (8 * minRun + 9 <= X && X <= 10 * minRun + 9)
            {
                // add x_1=MIN+1, x_2=MIN, x_3=MIN+2, x_4=2MIN+2, x_5=X-newTotal  to runs
                newTotal = 5 * minRun + 5;
            }
            else if (13 * minRun + 15 <= X && X <= 16 * minRun + 17)
            {
                // add x_1=MIN+1, x_2=MIN, x_3=MIN+2, x_4=2MIN+2, x_5=3MIN+4, x_6=X-newTotal  to runs
                newTotal = 8 * minRun + 9;
            }

            runs.Add(0, X - newTotal);
        }

        runs.Add(0, X);
    }
}