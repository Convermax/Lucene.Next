using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.FilterDirectoryReader;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestFilterDirectoryReader : LuceneTestCase
{
    private class DummySubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return reader;
        }
    }

    private class DummyFilterDirectoryReader : FilterDirectoryReader
    {
        public DummyFilterDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.DirectoryReader wrapped = new DummyFilterDirectoryReader(reader);
        // Calling close() on the original reader and wrapped reader should only close
        // the original reader once (as per Closeable.close() contract that close() is
        // idempotent)
        IList<Org.Apache.Lucene.Index.DirectoryReader> readers = DummyArrays.AsList(reader, wrapped);
        Collections.Shuffle(readers, Random());
        IOUtils.Dispose(readers);
        w.Dispose();
        dir.Dispose();
    }

    private class NumDocsCountingSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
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

            private readonly Org.Apache.Lucene.Index.LeafReader reader;
            private readonly NumDocsCountingSubReaderWrapper pclass;
            public AnonymousFilterLeafReader(Org.Apache.Lucene.Index.LeafReader reader, NumDocsCountingSubReaderWrapper pclass) : base(reader)
            {
                this.reader = reader;
                this.pclass = pclass;
            }
        }
    }

    private class NumDocsCountingFilterDirectoryReader : FilterDirectoryReader
    {
        private readonly AtomicInt64 numDocsCallCount;
        public NumDocsCountingFilterDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in, AtomicInt64 numDocsCallCount) : base(@in, new NumDocsCountingSubReaderWrapper(numDocsCallCount))
        {
            this.numDocsCallCount = numDocsCallCount;
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(w);
        w.Dispose();
        AtomicInt64 numDocsCallCount = new AtomicInt64();
        Org.Apache.Lucene.Index.DirectoryReader directoryReaderWrapper = new NumDocsCountingFilterDirectoryReader(directoryReader, numDocsCallCount);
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
        public DummyLastingFilterDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
            cacheHelper = (@in.GetReaderCacheHelper() == null) ? null : new DelegatingCacheHelper(@in.GetReaderCacheHelper());
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.DirectoryReader wrapped = new DummyLastingFilterDirectoryReader(reader);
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