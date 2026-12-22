using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Index;
public class TestMergePolicy : LuceneTestCase
{
    public virtual void TestWaitForOneMerge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            MergePolicy.MergeSpecification ms = CreateRandomMergeSpecification(dir, 1 + Random().NextInt(10));
            foreach (MergePolicy.OneMerge m in ms.merges)
            {
                AssertFalse(m.HasCompletedSuccessfully().IsPresent());
            }

            ThreadWrapper t = new ThreadWrapper((() =>
            {
                try
                {
                    foreach (MergePolicy.OneMerge m in ms.merges)
                    {
                        m.Dispose(true, false, ((_) =>
                        {
                        }));
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(nameof(IOException), e);
                }
            }));
            t.Start();
            AssertTrue(ms.Await(100, TimeUnit.HOURS));
            foreach (MergePolicy.OneMerge m in ms.merges)
            {
                AssertTrue(m.HasCompletedSuccessfully().Get());
            }

            t.Join();
        }
    }

    public virtual void TestTimeout()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            MergePolicy.MergeSpecification ms = CreateRandomMergeSpecification(dir, 3);
            foreach (MergePolicy.OneMerge m in ms.merges)
            {
                AssertFalse(m.HasCompletedSuccessfully().IsPresent());
            }

            ThreadWrapper t = new ThreadWrapper((() =>
            {
                try
                {
                    ms.merges[0].Dispose(true, false, ((_) =>
                    {
                    }));
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(nameof(IOException), e);
                }
            }));
            t.Start();
            AssertFalse(ms.Await(10, TimeUnit.MILLISECONDS));
            AssertFalse(ms.merges[1].HasCompletedSuccessfully().IsPresent());
            t.Join();
        }
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestTimeoutLargeNumberOfMerges()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            MergePolicy.MergeSpecification ms = CreateRandomMergeSpecification(dir, 10000);
            foreach (MergePolicy.OneMerge m in ms.merges)
            {
                AssertFalse(m.HasCompletedSuccessfully().IsPresent());
            }

            AtomicInt32 i = new AtomicInt32(0);
            AtomicBoolean stop = new AtomicBoolean(false);
            ThreadWrapper t = new ThreadWrapper((() =>
            {
                while (stop.Get() == false)
                {
                    try
                    {
                        ms.merges[i.GetAndIncrement()].Dispose(true, false, ((_) =>
                        {
                        }));
                        Thread.Sleep(1);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
                    }
                }
            }));
            t.Start();
            AssertFalse(ms.Await(10, TimeUnit.MILLISECONDS));
            stop.Set(true);
            t.Join();
            for (int j = 0; j < ms.merges.Count; j++)
            {
                if (j < i.Get())
                {
                    AssertTrue(ms.merges[j].HasCompletedSuccessfully().Get());
                }
                else
                {
                    AssertFalse(ms.merges[j].HasCompletedSuccessfully().IsPresent());
                }
            }
        }
    }

    public virtual void TestFinishTwice()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            MergePolicy.MergeSpecification spec = CreateRandomMergeSpecification(dir, 1);
            MergePolicy.OneMerge oneMerge = spec.merges[0];
            oneMerge.Dispose(true, false, ((_) =>
            {
            }));
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => oneMerge.Dispose(false, false, ((_) =>
            {
            }))));
        }
    }

    public virtual void TestTotalMaxDoc()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            MergePolicy.MergeSpecification spec = CreateRandomMergeSpecification(dir, 1);
            int docs = 0;
            MergePolicy.OneMerge oneMerge = spec.merges[0];
            foreach (SegmentCommitInfo info in oneMerge.segments)
            {
                docs += info.info.MaxDoc();
            }

            AssertEquals(docs, oneMerge.totalMaxDoc);
        }
    }

    private static MergePolicy.MergeSpecification CreateRandomMergeSpecification(Lucene.Store.Directory dir, int numMerges)
    {
        MergePolicy.MergeSpecification ms = new MergePolicy.MergeSpecification();
        for (int ii = 0; ii < numMerges; ++ii)
        {
            Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, TestUtil.RandomSimpleString(Random()), Random().NextInt(1000), Random().NextBoolean(), false, null, Collections.EmptyMap<string, string>(), Encoding.ASCII.GetBytes(TestUtil.RandomSimpleString(Random(), StringHelper.ID_LENGTH, StringHelper.ID_LENGTH)), Collections.EmptyMap<string, string>(), null);
            IList<SegmentCommitInfo> segments = new List<SegmentCommitInfo>();
            segments.Add(new SegmentCommitInfo(si, 0, 0, 0, 0, 0, StringHelper.RandomId()));
            ms.Add(new MergePolicy.OneMerge(segments));
        }

        return ms;
    }
}