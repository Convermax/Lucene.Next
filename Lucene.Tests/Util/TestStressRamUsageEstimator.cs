using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestStressRamUsageEstimator : LuceneTestCase
{
    internal class Entry
    {
        internal object o;
        internal Entry next;
        public virtual Entry CreateNext(object o)
        {
            Entry e = new Entry();
            e.o = o;
            e.next = next;
            this.next = e;
            return e;
        }
    }

    internal volatile object guard;
    // This shows an easy stack overflow because we're counting recursively.
    [Nightly]
    public virtual void TestLargeSetOfByteArrays()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long before = GC.GetGCMemoryInfo().TotalCommittedBytes;
        object[] all = new object[1000000];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = new byte[Random().NextInt(3)];
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long after = GC.GetGCMemoryInfo().TotalCommittedBytes;
        DummySystem.@out.Println("mx:  " + RamUsageEstimator.HumanReadableUnits(after - before));
        DummySystem.@out.Println("rue: " + RamUsageEstimator.HumanReadableUnits(ShallowSizeOf(all)));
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

    [Nightly]
    public virtual void TestSimpleByteArrays()
    {
        object[][] all = new object[0][];
        try
        {
            while (true)
            {
                // Check the current memory consumption and provide the estimate.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                long estimated = ShallowSizeOf(all);
                if (estimated > 50 * RamUsageEstimator.ONE_MB)
                {
                    break;
                }

                // Make another batch of objects.
                object[] seg = new object[100000];
                all = ArrayUtil.GrowExact(all, all.Length + 1);
                all[all.Length - 1] = seg;
                for (int i = 0; i < seg.Length; i++)
                {
                    seg[i] = new byte[Random().NextInt(7)];
                }
            }
        }
        catch (OutOfMemoryException _)
        {
        }
    }
}
