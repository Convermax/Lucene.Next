using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
public class TestIndexReaderClose : LuceneTestCase
{
    public virtual void TestCloseUnderException()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(Random(), new MockAnalyzer(Random())));
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Commit();
        writer.Dispose();
        int iters = 1000 + 1 + Random().NextInt(20);
        for (int j = 0; j < iters; j++)
        {
            Org.Apache.Lucene.Index.DirectoryReader open = DirectoryReader.Open(dir);
            bool throwOnClose = !Rarely();
            LeafReader leaf = GetOnlyLeafReader(open);
            FilterLeafReader reader = new AnonymousFilterLeafReader(leaf, throwOnClose);
            int listenerCount = Random().NextInt(20);
            AtomicInt32 count = new AtomicInt32();
            bool faultySet = false;
            for (int i = 0; i < listenerCount; i++)
            {
                if (Rarely())
                {
                    faultySet = true;
                    reader.GetReaderCacheHelper().AddClosedListener(new FaultyListener());
                }
                else
                {
                    count.IncrementAndGet();
                    reader.GetReaderCacheHelper().AddClosedListener(new CountListener(count, reader.GetReaderCacheHelper().GetKey()));
                }
            }

            if (!faultySet && !throwOnClose)
            {
                reader.GetReaderCacheHelper().AddClosedListener(new FaultyListener());
            }

            InvalidOperationException expected = ExpectThrows(typeof(InvalidOperationException), (() => reader.Dispose()));
            if (throwOnClose)
            {
                AssertEquals("BOOM!", expected.GetMessage());
            }
            else
            {
                AssertEquals("GRRRRRRRRRRRR!", expected.GetMessage());
            }

            ExpectThrows(typeof(ObjectDisposedException), (() => reader.Terms("someField")));
            if (Random().NextBoolean())
            {
                // call it again
                reader.Dispose();
            }

            AssertEquals(0, count.Get());
        }

        dir.Dispose();
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }

        protected override void DoClose()
        {
            try
            {
                base.DoClose();
            }
            finally
            {
                if (throwOnClose)
                {
                    throw new InvalidOperationException("BOOM!");
                }
            }
        }

        private readonly Org.Apache.Lucene.Index.LeafReader leaf;
        private readonly bool throwOnClose;
        public AnonymousFilterLeafReader(Org.Apache.Lucene.Index.LeafReader leaf, bool throwOnClose) : base(leaf)
        {
            this.leaf = leaf;
            this.throwOnClose = throwOnClose;
        }
    }

    public virtual void TestCoreListenerOnWrapperWithDifferentCacheKey()
    {
        RandomIndexWriter w = new RandomIndexWriter(Random(), NewDirectory());
        int numDocs = TestUtil.NextInt(Random(), 1, 5);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            if (Random().NextBoolean())
            {
                w.Commit();
            }
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(w.w.GetDirectory());
        LeafReader leafReader = new AssertingLeafReader(GetOnlyLeafReader(reader));
        int numListeners = TestUtil.NextInt(Random(), 1, 10);
        IList<IndexReader.ClosedListener> listeners = new List();
        AtomicInt32 counter = new AtomicInt32(numListeners);
        for (int i = 0; i < numListeners; ++i)
        {
            CountListener listener = new CountListener(counter, leafReader.GetCoreCacheHelper().GetKey());
            listeners.Add(listener);
            leafReader.GetCoreCacheHelper().AddClosedListener(listener);
        }

        for (int i = 0; i < 100; ++i)
        {
            leafReader.GetCoreCacheHelper().AddClosedListener(listeners[Random().NextInt(listeners.Count)]);
        }

        AssertEquals(numListeners, counter.Get());
        // make sure listeners are registered on the wrapped reader and that closing any of them has the
        // same effect
        if (Random().NextBoolean())
        {
            reader.Dispose();
        }
        else
        {
            leafReader.Dispose();
        }

        AssertEquals(0, counter.Get());
        w.w.GetDirectory().Dispose();
    }

    private sealed class CountListener : IndexReader.ClosedListener
    {
        private readonly AtomicInt32 count;
        private readonly object coreCacheKey;
        public CountListener(AtomicInt32 count, object coreCacheKey)
        {
            this.count = count;
            this.coreCacheKey = coreCacheKey;
        }

        public void OnClose(IndexReader.CacheKey coreCacheKey)
        {
            AssertSame(this.coreCacheKey, coreCacheKey);
            count.DecrementAndGet();
        }
    }

    private sealed class FaultyListener : IndexReader.ClosedListener
    {
        public void OnClose(IndexReader.CacheKey cacheKey)
        {
            throw new InvalidOperationException("GRRRRRRRRRRRR!");
        }
    }

    public virtual void TestRegisterListenerOnClosedReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        w.Dispose();
        // The reader is open, everything should work
        r.GetReaderCacheHelper().AddClosedListener(((key) =>
        {
        }));
        r.Leaves()[0].Reader().GetReaderCacheHelper().AddClosedListener(((key) =>
        {
        }));
        r.Leaves()[0].Reader().GetCoreCacheHelper().AddClosedListener(((key) =>
        {
        }));
        // But now we close
        r.Dispose();
        ExpectThrows(typeof(ObjectDisposedException), (() => r.GetReaderCacheHelper().AddClosedListener(((key) =>
        {
        }))));
        ExpectThrows(typeof(ObjectDisposedException), (() => r.Leaves()[0].Reader().GetReaderCacheHelper().AddClosedListener(((key) =>
        {
        }))));
        ExpectThrows(typeof(ObjectDisposedException), (() => r.Leaves()[0].Reader().GetCoreCacheHelper().AddClosedListener(((key) =>
        {
        }))));
        dir.Dispose();
    }
}