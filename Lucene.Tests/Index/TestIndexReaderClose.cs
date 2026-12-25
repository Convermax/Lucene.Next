using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexReaderClose : LuceneTestCase
{
    public virtual void TestCloseUnderException()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(Random(), new MockAnalyzer(Random())));
        writer.AddDocument(new Document());
        writer.Commit();
        writer.Dispose();
        int iters = 1000 + 1 + Random().NextInt(20);
        for (int j = 0; j < iters; j++)
        {
            DirectoryReader open = DirectoryReader.Open(dir);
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
                    reader.ReaderCacheHelper.AddClosedListener(new FaultyListener().OnClose);
                }
                else
                {
                    count.IncrementAndGet();
                    reader.ReaderCacheHelper.AddClosedListener(new CountListener(count, reader.ReaderCacheHelper.Key).OnClose);
                }
            }

            if (!faultySet && !throwOnClose)
            {
                reader.ReaderCacheHelper.AddClosedListener(new FaultyListener().OnClose);
            }

            InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => reader.Dispose());
            if (throwOnClose)
            {
                AssertEquals("BOOM!", expected.GetMessage());
            }
            else
            {
                AssertEquals("GRRRRRRRRRRRR!", expected.GetMessage());
            }

            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => reader.GetTerms("someField"));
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
        public override ICacheHelper CoreCacheHelper => @in.CoreCacheHelper;

        public override ICacheHelper ReaderCacheHelper => @in.ReaderCacheHelper;

        protected internal override void DoClose()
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

        private readonly bool throwOnClose;
        public AnonymousFilterLeafReader(LeafReader leaf, bool throwOnClose) : base(leaf)
        {
            this.throwOnClose = throwOnClose;
        }
    }

    public virtual void TestCoreListenerOnWrapperWithDifferentCacheKey()
    {
        RandomIndexWriter w = new RandomIndexWriter(Random(), NewDirectory());
        int numDocs = TestUtil.NextInt(Random(), 1, 5);
        for (int i = 0; i < numDocs; ++i)
        {
            w.AddDocument(new Document());
            if (Random().NextBoolean())
            {
                w.Commit();
            }
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(w.w.Directory);
        LeafReader leafReader = new AssertingLeafReader(GetOnlyLeafReader(reader));
        int numListeners = TestUtil.NextInt(Random(), 1, 10);
        IList<IndexReader.ClosedListener> listeners = new List<IndexReader.ClosedListener>();
        AtomicInt32 counter = new AtomicInt32(numListeners);
        for (int i = 0; i < numListeners; ++i)
        {
            CountListener listener = new CountListener(counter, leafReader.CoreCacheHelper.Key);
            listeners.Add(listener.OnClose);
            leafReader.CoreCacheHelper.AddClosedListener(listener.OnClose);
        }

        for (int i = 0; i < 100; ++i)
        {
            leafReader.CoreCacheHelper.AddClosedListener(listeners[Random().NextInt(listeners.Count)]);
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
        w.w.Directory.Dispose();
    }

    private sealed class CountListener/* : IndexReader.ClosedListener*/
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

    private sealed class FaultyListener /*: IndexReader.ClosedListener*/
    {
        public void OnClose(IndexReader.CacheKey cacheKey)
        {
            throw new InvalidOperationException("GRRRRRRRRRRRR!");
        }
    }

    public virtual void TestRegisterListenerOnClosedReader()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(w);
        w.Dispose();
        // The reader is open, everything should work
        r.ReaderCacheHelper.AddClosedListener((_) =>
        {
        });
        r.Leaves[0].Reader.ReaderCacheHelper.AddClosedListener((_) =>
        {
        });
        r.Leaves[0].Reader.CoreCacheHelper.AddClosedListener((_) =>
        {
        });
        // But now we close
        r.Dispose();
        ExpectThrows(typeof(ObjectDisposedException), () => r.ReaderCacheHelper.AddClosedListener((_) =>
        {
        }));
        ExpectThrows(typeof(ObjectDisposedException), () => r.Leaves[0].Reader.ReaderCacheHelper.AddClosedListener((_) =>
        {
        }));
        ExpectThrows(typeof(ObjectDisposedException), () => r.Leaves[0].Reader.CoreCacheHelper.AddClosedListener((_) =>
        {
        }));
        dir.Dispose();
    }
}
