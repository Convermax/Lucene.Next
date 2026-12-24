using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestSentinelIntSet : LuceneTestCase
{
    public virtual void Test()
    {
        SentinelIntSet set = new SentinelIntSet(10, -1);
        AssertFalse(set.Exists(50));
        set.Put(50);
        AssertTrue(set.Exists(50));
        AssertEquals(1, set.Size());
        AssertEquals(-11, set.Find(10));
        AssertEquals(1, set.Size());
        set.Clear();
        AssertEquals(0, set.Size());
        AssertEquals(50, set.Hash(50));
        // force a rehash
        for (int i = 0; i < 20; i++)
        {
            set.Put(i);
        }

        AssertEquals(20, set.Size());
        AssertEquals(24, set.rehashCount);
    }

    public virtual void TestRandom()
    {
        for (int i = 0; i < 10000; i++)
        {
            int initSz = Random().NextInt(20);
            int num = Random().NextInt(30);
            int maxVal = (Random().NextBoolean() ? Random().NextInt(50) : Random().NextInt(int.MaxValue)) + 1;
            HashSet<int> a = new HashSet<int>(initSz);
            SentinelIntSet b = new SentinelIntSet(initSz, -1);
            for (int j = 0; j < num; j++)
            {
                int val = Random().NextInt(maxVal);
                bool exists = !a.Add(val);
                bool existsB = b.Exists(val);
                AssertEquals(exists, existsB);
                int slot = b.Find(val);
                AssertEquals(exists, slot >= 0);
                b.Put(val);
                AssertEquals(a.Count, b.Size());
            }
        }
    }
}
