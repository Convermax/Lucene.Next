using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Index;
public class TestTragicIndexWriterDeadlock : LuceneTestCase
{
    public virtual void TestDeadlockExcNRTReaderCommit()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        if (iwc.GetMergeScheduler() is ConcurrentMergeScheduler)
        {
            iwc.SetMergeScheduler(new AnonymousSuppressingConcurrentMergeScheduler());
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean done = new AtomicBoolean();
        ThreadWrapper commitThread = new AnonymousThreadWrapper(startingGun, done, w);
        commitThread.Start();
        Org.Apache.Lucene.Index.DirectoryReader r0 = DirectoryReader.Open(w);
        ThreadWrapper nrtThread = new AnonymousThreadWrapper1(r0, startingGun, done);
        nrtThread.Start();
        dir.SetRandomIOExceptionRate(.1);
        startingGun.CountDown();
        commitThread.Join();
        nrtThread.Join();
        dir.SetRandomIOExceptionRate(0.0);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSuppressingConcurrentMergeScheduler : SuppressingConcurrentMergeScheduler
    {
        protected override bool IsOK(Exception th)
        {
            return true;
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                while (done.Get() == false)
                {
                    w.AddDocument(new Org.Apache.Lucene.Document.Document());
                    w.Commit();
                }
            }
            catch (Exception t)
            {
                done.Set(true); // System.out.println("commit exc:");
            // t.printStackTrace(System.out);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly AtomicBoolean done;
        private readonly Org.Apache.Lucene.Index.IndexWriter w;
        public AnonymousThreadWrapper(CountDownLatch startingGun, AtomicBoolean done, Org.Apache.Lucene.Index.IndexWriter w)
        {
            this.startingGun = startingGun;
            this.done = done;
            this.w = w;
        }
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            Org.Apache.Lucene.Index.DirectoryReader r = r0;
            try
            {
                try
                {
                    startingGun.Await();
                    while (done.Get() == false)
                    {
                        Org.Apache.Lucene.Index.DirectoryReader oldReader = r;
                        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(oldReader);
                        if (r2 != null)
                        {
                            r = r2;
                            oldReader.DecRef();
                        }
                    }
                }
                finally
                {
                    r.Dispose();
                }
            }
            catch (Exception t)
            {
                done.Set(true); // System.out.println("nrt exc:");
            // t.printStackTrace(System.out);
            }
        }

        private readonly Org.Apache.Lucene.Index.DirectoryReader r0;
        private readonly CountDownLatch startingGun;
        private readonly AtomicBoolean done;
        public AnonymousThreadWrapper1(Org.Apache.Lucene.Index.DirectoryReader r0, CountDownLatch startingGun, AtomicBoolean done)
        {
            this.r0 = r0;
            this.startingGun = startingGun;
            this.done = done;
        }
    }

    // LUCENE-7570
    public virtual void TestDeadlockStalledMerges()
    {
        DoTestDeadlockStalledMerges(false);
    }

    public virtual void TestDeadlockStalledFullFlushMerges()
    {
        DoTestDeadlockStalledMerges(true);
    }

    private void DoTestDeadlockStalledMerges(bool mergeOnFlush)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig().SetMaxFullFlushMergeWaitMillis(mergeOnFlush ? 1000 : 0);
        // so we merge every 2 segments:
        LogMergePolicy mp = new LogDocMergePolicy();
        mp.SetMergeFactor(2);
        iwc.SetMergePolicy(mp);
        CountDownLatch done = new CountDownLatch(1);
        ConcurrentMergeScheduler cms = new AnonymousConcurrentMergeScheduler(done);
        // so we stall once the 2nd merge wants to run:
        cms.SetMaxMergesAndThreads(1, 1);
        iwc.SetMergeScheduler(cms);
        // so we write a segment every 2 indexed docs:
        iwc.SetMaxBufferedDocs(2);
        Org.Apache.Lucene.Index.IndexWriter w = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        // w writes first segment
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        // w writes second segment, and kicks off merge, that takes forever (done.await)
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        // w writes third segment
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        InvalidOperationException e = ExpectThrows(typeof(InvalidOperationException), (() => w.Commit()));
        AssertTrue(e.GetMessage(), e.GetMessage().StartsWith("this writer hit an unrecoverable error"));
        // w writes fourth segment, and commit flushes and kicks off merge that stalls
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            // let merge takes forever, until commit thread is stalled
            try
            {
                done.Await();
            }
            catch (InterruptedException ie)
            {
                Thread.CurrentThread().Interrupt();
                throw new Exception(ie);
            }

            base.DoMerge(mergeSource, merge);
        }

        protected override void DoStall()
        {
            lock (this)
            {
                done.CountDown();
                base.DoStall();
            }
        }

        protected override void HandleMergeException(Exception exc)
        {
        }

        private readonly CountDownLatch done;
        public AnonymousConcurrentMergeScheduler(CountDownLatch done)
        {
            this.done = done;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override void MergeSuccess(MergePolicy.OneMerge merge)
        {
            // tragedy strikes!
            throw new OutOfMemoryException();
        }
    }
}