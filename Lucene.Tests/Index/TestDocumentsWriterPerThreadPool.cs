using J2N;
using J2N.Threading.Atomic;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestDocumentsWriterPerThreadPool : LuceneTestCase
{
    public virtual void TestLockReleaseAndClose()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            DocumentsWriterPerThreadPool pool = new DocumentsWriterPerThreadPool((() => new DocumentsWriterPerThread(Util.Version.LATEST.major, "", directory, directory, NewIndexWriterConfig(), new DocumentsWriterDeleteQueue(null), null, new AtomicInt64(), false)));
            DocumentsWriterPerThread first = pool.GetAndLock();
            AssertEquals(1, pool.Count());
            DocumentsWriterPerThread second = pool.GetAndLock();
            AssertEquals(2, pool.Count());
            pool.MarksAsFreeAndUnlock(first);
            AssertEquals(2, pool.Count());
            DocumentsWriterPerThread third = pool.GetAndLock();
            AssertSame(first, third);
            AssertEquals(2, pool.Count());
            pool.Checkout(third);
            AssertEquals(1, pool.Count());
            pool.Dispose();
            AssertEquals(1, pool.Count());
            pool.MarksAsFreeAndUnlock(second);
            AssertEquals(1, pool.Count());
            foreach (DocumentsWriterPerThread lastPerThead in pool.FilterAndLock(((_) => true)))
            {
                pool.Checkout(lastPerThead);
                lastPerThead.Unlock();
            }

            AssertEquals(0, pool.Count());
        }
    }

    public virtual void TestCloseWhileNewWritersLocked()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            DocumentsWriterPerThreadPool pool = new DocumentsWriterPerThreadPool((() => new DocumentsWriterPerThread(Util.Version.LATEST.major, "", directory, directory, NewIndexWriterConfig(), new DocumentsWriterDeleteQueue(null), null, new AtomicInt64(), false)));
            DocumentsWriterPerThread first = pool.GetAndLock();
            pool.LockNewWriters();
            CountDownLatch latch = new CountDownLatch(1);
            ThreadWrapper t = new ThreadWrapper((() =>
            {
                try
                {
                    latch.CountDown();
                    pool.GetAndLock();
                    Fail();
                }
                catch (ObjectDisposedException _)
                {
                }
            }));
            t.Start();
            latch.Await();
            while (t.GetState().Equals(System.Threading.ThreadState.WaitSleepJoin) == false)//ThreadState.WAITING) == false)
            {
                Thread.Yield();
            }

            first.Unlock();
            pool.Dispose();
            pool.UnlockNewWriters();
            foreach (DocumentsWriterPerThread perThread in pool.FilterAndLock(((_) => true)))
            {
                AssertTrue(pool.Checkout(perThread));
                perThread.Unlock();
            }

            AssertEquals(0, pool.Count());
        }
    }
}
