using Lucene.Documents;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestFilterDirectoryReader : LuceneTestCase
{
    private class DummySubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return reader;
        }
    }

    private class DummyFilterDirectoryReader : FilterDirectoryReader
    {
        public DummyFilterDirectoryReader(DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new DummyFilterDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    public virtual void TestDoubleClose()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        DirectoryReader reader = DirectoryReader.Open(w);
        DirectoryReader wrapped = new DummyFilterDirectoryReader(reader);
        // Calling close() on the original reader and wrapped reader should only close
        // the original reader once (as per Closeable.close() contract that close() is
        // idempotent)
        IList<DirectoryReader> readers = Arrays.AsList(reader, wrapped);
        Collections.Shuffle(readers, Random());
        IOUtils.Dispose(readers);
        w.Dispose();
        dir.Dispose();
    }

    private class NumDocsCountingSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        private readonly AtomicInt64 numDocsCallCount;
        internal NumDocsCountingSubReaderWrapper(AtomicInt64 numDocsCallCount)
        {
            this.numDocsCallCount = numDocsCallCount;
        }

        public override LeafReader Wrap(LeafReader reader)
        {
            return new AnonymousFilterLeafReader(reader, this);
        }

        private sealed class AnonymousFilterLeafReader : FilterLeafReader
        {
            public override int NumDocs()
            {
                this.pclass.numDocsCallCount.IncrementAndGet();
                return base.NumDocs();
            }

            public override CacheHelper GetCoreCacheHelper()
            {
                return @in.GetCoreCacheHelper();
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return @in.GetReaderCacheHelper();
            }

            private readonly LeafReader reader;
            private readonly NumDocsCountingSubReaderWrapper pclass;
            public AnonymousFilterLeafReader(LeafReader reader, NumDocsCountingSubReaderWrapper pclass) : base(reader)
            {
                this.reader = reader;
                this.pclass = pclass;
            }
        }
    }

    private class NumDocsCountingFilterDirectoryReader : FilterDirectoryReader
    {
        private readonly AtomicInt64 numDocsCallCount;
        public NumDocsCountingFilterDirectoryReader(DirectoryReader @in, AtomicInt64 numDocsCallCount) : base(@in, new NumDocsCountingSubReaderWrapper(numDocsCallCount))
        {
            this.numDocsCallCount = numDocsCallCount;
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new NumDocsCountingFilterDirectoryReader(@in, numDocsCallCount);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    public virtual void TestFilterDirectoryReaderNumDocsIsLazy()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        DirectoryReader directoryReader = DirectoryReader.Open(w);
        w.Dispose();
        AtomicInt64 numDocsCallCount = new AtomicInt64();
        DirectoryReader directoryReaderWrapper = new NumDocsCountingFilterDirectoryReader(directoryReader, numDocsCallCount);
        AssertEquals(0L, numDocsCallCount.Get());
        AssertEquals(1, directoryReaderWrapper.NumDocs());
        // one segment, so called once
        AssertEquals(1L, numDocsCallCount.Get());
        AssertEquals(1, directoryReaderWrapper.NumDocs());
        AssertEquals(1L, numDocsCallCount.Get());
        directoryReader.Dispose();
        dir.Dispose();
    }

    private class DummyLastingFilterDirectoryReader : FilterDirectoryReader
    {
        private readonly CacheHelper cacheHelper;
        public DummyLastingFilterDirectoryReader(DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
            cacheHelper = (@in.GetReaderCacheHelper() == null) ? null : new DelegatingCacheHelper(@in.GetReaderCacheHelper());
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new DummyFilterDirectoryReader(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return cacheHelper;
        }
    }

    public virtual void TestDelegatingCacheHelper()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        DirectoryReader reader = DirectoryReader.Open(w);
        DirectoryReader wrapped = new DummyLastingFilterDirectoryReader(reader);
        AssertNotEquals(reader.GetReaderCacheHelper(), wrapped.GetReaderCacheHelper());
        AssertNotEquals(reader.GetReaderCacheHelper().GetKey(), wrapped.GetReaderCacheHelper().GetKey());
        AtomicInt32 closeCalledCounter = new AtomicInt32(0);
        wrapped.GetReaderCacheHelper().AddClosedListener(((key) =>
        {
            closeCalledCounter.IncrementAndGet();
            AssertSame(key, wrapped.GetReaderCacheHelper().GetKey());
        }));
        reader.Dispose();
        AssertEquals(1, closeCalledCounter.Get());
        wrapped.Dispose();
        AssertEquals(1, closeCalledCounter.Get());
        w.Dispose();
        dir.Dispose();
    }
}
