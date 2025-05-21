using static Lucene.Index.DocumentsWriterDeleteQueue;
using static Lucene.Index.PrefixCodedTerms;
using Lucene.Search;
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
public class TestDocumentsWriterDeleteQueue : LuceneTestCase
{
    public virtual void TestUpdateDeleteSlices()
    {
        DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
        int size = 200 + Random().NextInt(500) * RANDOM_MULTIPLIER;
        int[] ids = new int[size];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = Random().NextInt();
        }

        Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice slice1 = queue.NewSlice();
        Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice slice2 = queue.NewSlice();
        BufferedUpdates bd1 = new BufferedUpdates("bd1");
        BufferedUpdates bd2 = new BufferedUpdates("bd2");
        int last1 = 0;
        int last2 = 0;
        HashSet<Term> uniqueValues = new HashSet<Term>();
        for (int j = 0; j < ids.Length; j++)
        {
            int i = ids[j];
            // create an array here since we compare identity below against tailItem
            Term[] term = new Term[]
            {
                new Term("id", i.ToString())
            };
            uniqueValues.Add(term[0]);
            queue.AddDelete(term);
            if (Random().NextInt(20) == 0 || j == ids.Length - 1)
            {
                queue.UpdateSlice(slice1);
                AssertTrue(slice1.IsTailItem(term));
                slice1.Apply(bd1, j);
                AssertAllBetween(last1, j, bd1, ids);
                last1 = j + 1;
            }

            if (Random().NextInt(10) == 5 || j == ids.Length - 1)
            {
                queue.UpdateSlice(slice2);
                AssertTrue(slice2.IsTailItem(term));
                slice2.Apply(bd2, j);
                AssertAllBetween(last2, j, bd2, ids);
                last2 = j + 1;
            }

            AssertEquals(uniqueValues.Count, queue.NumGlobalTermDeletes());
        }

        AssertEquals(uniqueValues, bd1.deleteTerms.KeySet());
        AssertEquals(uniqueValues, bd2.deleteTerms.KeySet());
        HashSet<Term> frozenSet = new HashSet<Term>();
        BytesRefBuilder bytesRef = new BytesRefBuilder();
        Lucene.Index.PrefixCodedTerms.TermIterator iter = queue.FreezeGlobalBuffer(null).deleteTerms.GetEnumerator();
        while (iter.Next() != null)
        {
            bytesRef.CopyBytes(iter.bytes);
            frozenSet.Add(new Term(iter.Field(), bytesRef.ToBytesRef()));
        }

        AssertEquals(uniqueValues, frozenSet);
        AssertEquals("num deletes must be 0 after freeze", 0, queue.NumGlobalTermDeletes());
    }

    private void AssertAllBetween(int start, int end, BufferedUpdates deletes, int[] ids)
    {
        for (int i = start; i <= end; i++)
        {
            AssertEquals(end, deletes.deleteTerms[new Term("id", ids[i].ToString())]);
        }
    }

    public virtual void TestClear()
    {
        DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
        AssertFalse(queue.AnyChanges());
        queue.Clear();
        AssertFalse(queue.AnyChanges());
        int size = 200 + Random().NextInt(500) * RANDOM_MULTIPLIER;
        for (int i = 0; i < size; i++)
        {
            Term term = new Term("id", "" + i);
            if (Random().NextInt(10) == 0)
            {
                queue.AddDelete(new TermQuery(term));
            }
            else
            {
                queue.AddDelete(term);
            }

            AssertTrue(queue.AnyChanges());
            if (Random().NextInt(10) == 0)
            {
                queue.Clear();
                queue.TryApplyGlobalSlice();
                AssertFalse(queue.AnyChanges());
            }
        }
    }

    public virtual void TestAnyChanges()
    {
        DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
        int size = 200 + Random().NextInt(500) * RANDOM_MULTIPLIER;
        int termsSinceFreeze = 0;
        int queriesSinceFreeze = 0;
        for (int i = 0; i < size; i++)
        {
            Term term = new Term("id", "" + i);
            if (Random().NextInt(10) == 0)
            {
                queue.AddDelete(new TermQuery(term));
                queriesSinceFreeze++;
            }
            else
            {
                queue.AddDelete(term);
                termsSinceFreeze++;
            }

            AssertTrue(queue.AnyChanges());
            if (Random().NextInt(5) == 0)
            {
                FrozenBufferedUpdates freezeGlobalBuffer = queue.FreezeGlobalBuffer(null);
                AssertEquals(termsSinceFreeze, freezeGlobalBuffer.deleteTerms.Size());
                AssertEquals(queriesSinceFreeze, freezeGlobalBuffer.deleteQueries.Length);
                queriesSinceFreeze = 0;
                termsSinceFreeze = 0;
                AssertFalse(queue.AnyChanges());
            }
        }
    }

    public virtual void TestPartiallyAppliedGlobalSlice()
    {
        DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
        System.Threading.Lock @lock = queue.globalBufferLock;
        @lock.Lock();
        ThreadWrapper t = new AnonymousThreadWrapper(queue);
        t.Start();
        t.Join();
        @lock.Unlock();
        AssertTrue("changes in del queue but not in slice yet", queue.AnyChanges());
        queue.TryApplyGlobalSlice();
        AssertTrue("changes in global buffer", queue.AnyChanges());
        FrozenBufferedUpdates freezeGlobalBuffer = queue.FreezeGlobalBuffer(null);
        AssertTrue(freezeGlobalBuffer.Any());
        AssertEquals(1, freezeGlobalBuffer.deleteTerms.Size());
        AssertFalse("all changes applied", queue.AnyChanges());
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            queue.AddDelete(new Term("foo", "bar"));
        }

        private readonly DocumentsWriterDeleteQueue queue;
        public AnonymousThreadWrapper(DocumentsWriterDeleteQueue queue)
        {
            this.queue = queue;
        }
    }

    public virtual void TestStressDeleteQueue()
    {
        DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
        HashSet<Term> uniqueValues = new HashSet<Term>();
        int size = 10000 + Random().NextInt(500) * RANDOM_MULTIPLIER;
        int[] ids = new int[size];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = Random().NextInt();
            uniqueValues.Add(new Term("id", ids[i].ToString()));
        }

        CountDownLatch latch = new CountDownLatch(1);
        AtomicInt32 index = new AtomicInt32(0);
        int numThreads = 2 + Random().NextInt(5);
        UpdateThread[] threads = new UpdateThread[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new UpdateThread(queue, index, ids, latch);
            threads[i].Start();
        }

        latch.CountDown();
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        foreach (UpdateThread updateThread in threads)
        {
            Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice slice = updateThread.slice;
            queue.UpdateSlice(slice);
            BufferedUpdates deletes = updateThread.deletes;
            slice.Apply(deletes, BufferedUpdates.MAX_INT);
            AssertEquals(uniqueValues, deletes.deleteTerms.KeySet());
        }

        queue.TryApplyGlobalSlice();
        HashSet<Term> frozenSet = new HashSet<Term>();
        BytesRefBuilder builder = new BytesRefBuilder();
        Lucene.Index.PrefixCodedTerms.TermIterator iter = queue.FreezeGlobalBuffer(null).deleteTerms.GetEnumerator();
        while (iter.Next() != null)
        {
            builder.CopyBytes(iter.bytes);
            frozenSet.Add(new Term(iter.Field(), builder.ToBytesRef()));
        }

        AssertEquals("num deletes must be 0 after freeze", 0, queue.NumGlobalTermDeletes());
        AssertEquals(uniqueValues.Count, frozenSet.Count);
        AssertEquals(uniqueValues, frozenSet);
    }

    public virtual void TestClose()
    {
        {
            DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
            AssertTrue(queue.IsOpen());
            queue.Dispose();
            if (Random().NextBoolean())
            {
                // double close
                queue.Dispose();
            }

            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() => queue.AddDelete(new Term("foo", "bar"))));
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() => queue.FreezeGlobalBuffer(null)));
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() => queue.AddDelete(MatchNoDocsQuery.INSTANCE)));
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() => queue.AddDocValuesUpdates(new DocValuesUpdate.NumericDocValuesUpdate(new Term("foo", "bar"), "foo", 1))));
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() => queue.Add(null)));
            // this is fine
            AssertNull(queue.MaybeFreezeGlobalBuffer());
            AssertFalse(queue.IsOpen());
        }

        {
            DocumentsWriterDeleteQueue queue = new DocumentsWriterDeleteQueue(null);
            queue.AddDelete(new Term("foo", "bar"));
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => queue.Dispose()));
            AssertTrue(queue.IsOpen());
            queue.TryApplyGlobalSlice();
            queue.FreezeGlobalBuffer(null);
            queue.Dispose();
            AssertFalse(queue.IsOpen());
        }
    }

    private class UpdateThread : ThreadWrapper
    {
        internal readonly DocumentsWriterDeleteQueue queue;
        internal readonly AtomicInt32 index;
        internal readonly int[] ids;
        internal readonly Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice slice;
        internal readonly BufferedUpdates deletes;
        internal readonly CountDownLatch latch;
        public UpdateThread(DocumentsWriterDeleteQueue queue, AtomicInt32 index, int[] ids, CountDownLatch latch)
        {
            this.queue = queue;
            this.index = index;
            this.ids = ids;
            this.slice = queue.NewSlice();
            deletes = new BufferedUpdates("deletes");
            this.latch = latch;
        }

        public override void Run()
        {
            try
            {
                latch.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }

            int i = 0;
            while ((i = index.GetAndIncrement()) < ids.Length)
            {
                Term term = new Term("id", ids[i].ToString());
                DocumentsWriterDeleteQueue.Node<Term> termNode = DocumentsWriterDeleteQueue.NewNode(term);
                queue.Add(termNode, slice);
                AssertTrue(slice.IsTail(termNode));
                slice.Apply(deletes, BufferedUpdates.MAX_INT);
            }
        }
    }
}