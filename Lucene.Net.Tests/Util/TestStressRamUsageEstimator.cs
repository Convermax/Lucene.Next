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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class TestStressRamUsageEstimator : LuceneTestCase
{
    internal class Entry
    {
        internal object o;
        internal Org.Apache.Lucene.Util.BaseSortTestCase.Entry next;
        public virtual Org.Apache.Lucene.Util.BaseSortTestCase.Entry CreateNext(object o)
        {
            Org.Apache.Lucene.Util.BaseSortTestCase.Entry e = new Org.Apache.Lucene.Util.BaseSortTestCase.Entry();
            e.o = o;
            e.next = next;
            this.next = e;
            return e;
        }
    }

    internal volatile object guard;
    // This shows an easy stack overflow because we're counting recursively.
    public virtual void TestLargeSetOfByteArrays()
    {
        System.Gc();
        long before = Runtime.GetRuntime().TotalMemory();
        object[] all = new object[1000000];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = new byte[Random().NextInt(3)];
        }

        System.Gc();
        long after = Runtime.GetRuntime().TotalMemory();
        System.@out.Println("mx:  " + RamUsageEstimator.HumanReadableUnits(after - before));
        System.@out.Println("rue: " + RamUsageEstimator.HumanReadableUnits(ShallowSizeOf(all)));
        guard = all;
    }

    private long ShallowSizeOf(object[] all)
    {
        long s = RamUsageEstimator.ShallowSizeOf(all);
        foreach (object o in all)
        {
            s += RamUsageEstimator.ShallowSizeOf(o);
        }

        return s;
    }

    private long ShallowSizeOf(object[][] all)
    {
        long s = RamUsageEstimator.ShallowSizeOf(all);
        foreach (object[] o in all)
        {
            s += RamUsageEstimator.ShallowSizeOf(o);
            foreach (object o2 in o)
            {
                s += RamUsageEstimator.ShallowSizeOf(o2);
            }
        }

        return s;
    }

    public virtual void TestSimpleByteArrays()
    {
        object[][] all = new object[0][];
        try
        {
            while (true)
            {
                // Check the current memory consumption and provide the estimate.
                System.Gc();
                long estimated = ShallowSizeOf(all);
                if (estimated > 50 * RamUsageEstimator.ONE_MB)
                {
                    break;
                }

                // Make another batch of objects.
                object[] seg = new object[10000];
                all = ArrayUtil.GrowExact(all, all.Length + 1);
                all[all.Length - 1] = seg;
                for (int i = 0; i < seg.Length; i++)
                {
                    seg[i] = new byte[Random().NextInt(7)];
                }
            }
        }
        catch (OutOfMemoryException e)
        {
        }
    }
}