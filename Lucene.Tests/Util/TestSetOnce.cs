using Lucene.Tests.Util;
//using Lucene.Util.SetOnce;
using J2N;

namespace Lucene.Util;

public class TestSetOnce : LuceneTestCase
{
    private sealed class SetOnceThread : ThreadWrapper
    {
        internal SetOnce<int> set;
        internal bool success = false;
        internal readonly Random RAND;
        public SetOnceThread(Random random)
        {
            RAND = new Random(random.NextInt());
        }

        [SuppressForbidden(reason: "Thread sleep")]
        public override void Run()
        {
            try
            {
                // sleep for a short time
                base.Sleep(RAND.NextInt(10));
                set.Set(int.Parse(GetName().Substring(2)));
                success = true;
            }
            catch (System.Threading.ThreadInterruptedException _)
            {
            }
            catch (Exception _)
            {
                // TODO: change exception type
                // expected.
                success = false;
            }
        }
    }

    public virtual void TestEmptyCtor()
    {
        SetOnce<int> set = new SetOnce<int>();
        AssertNull(set.TryGet(out int? dummy));
    }

    public virtual void TestSettingCtor()
    {
        SetOnce<int> set = new SetOnce<int>(5);
        AssertEquals(5, set.TryGet(out int? dummy));
        ExpectThrows(typeof(SetOnce.AlreadySetException), (() => set.Set(7)));
    }

    public virtual void DoTestSetOnce()
    {
        SetOnce<int> set = new SetOnce<int>();
        set.Set(5);
        AssertEquals(5, set.TryGet(out int? dummy));
        ExpectThrows(typeof(SetOnce.AlreadySetException), (() => set.Set(7)));
    }

    public virtual void TestTrySet()
    {
        SetOnce<int> set = new SetOnce<int>();
        AssertTrue(set.TrySet(5));
        AssertEquals(5, set.TryGet(out int? dummy));
        AssertFalse(set.TrySet(7));
        AssertEquals(5, set.TryGet(out int? anotherDummy));
    }

    public virtual void TestSetMultiThreaded()
    {
        SetOnce<int> set = new SetOnce<int>();
        SetOnceThread[] threads = new SetOnceThread[10];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new SetOnceThread(Random());
            threads[i].SetName("t-" + (i + 1));
            threads[i].set = set;
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Start();
        }

        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        foreach (SetOnceThread t in threads)
        {
            if (t.success)
            {
                int expectedVal = int.Parse(t.GetName().Substring(2));
                AssertEquals("thread " + t.GetName(), expectedVal, t.set.TryGet(out int? dummy));
            }
        }
    }
}
