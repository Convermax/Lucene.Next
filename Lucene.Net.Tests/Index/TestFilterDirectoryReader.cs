using Lucene.Document;
using static Lucene.Index.FilterDirectoryReader;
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
public class TestFilterDirectoryReader : LuceneTestCase
{
    private class DummySubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return reader;
        }
    }

    private class DummyFilterDirectoryReader : FilterDirectoryReader
    {
        public DummyFilterDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Lucene.Index.DirectoryReader wrapped = new DummyFilterDirectoryReader(reader);
        // Calling close() on the original reader and wrapped reader should only close
        // the original reader once (as per Closeable.close() contract that close() is
        // idempotent)
        IList<Lucene.Index.DirectoryReader> readers = DummyArrays.AsList(reader, wrapped);
        Collections.Shuffle(readers, Random());
        IOUtils.Dispose(readers);
        w.Dispose();
        dir.Dispose();
    }

    private class NumDocsCountingSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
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

            private readonly Lucene.Index.LeafReader reader;
            private readonly NumDocsCountingSubReaderWrapper pclass;
            public AnonymousFilterLeafReader(Lucene.Index.LeafReader reader, NumDocsCountingSubReaderWrapper pclass) : base(reader)
            {
                this.reader = reader;
                this.pclass = pclass;
            }
        }
    }

    private class NumDocsCountingFilterDirectoryReader : FilterDirectoryReader
    {
        private readonly AtomicInt64 numDocsCallCount;
        public NumDocsCountingFilterDirectoryReader(Lucene.Index.DirectoryReader @in, AtomicInt64 numDocsCallCount) : base(@in, new NumDocsCountingSubReaderWrapper(numDocsCallCount))
        {
            this.numDocsCallCount = numDocsCallCount;
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(w);
        w.Dispose();
        AtomicInt64 numDocsCallCount = new AtomicInt64();
        Lucene.Index.DirectoryReader directoryReaderWrapper = new NumDocsCountingFilterDirectoryReader(directoryReader, numDocsCallCount);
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
        public DummyLastingFilterDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new DummySubReaderWrapper())
        {
            cacheHelper = (@in.GetReaderCacheHelper() == null) ? null : new DelegatingCacheHelper(@in.GetReaderCacheHelper());
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        Lucene.Index.DirectoryReader wrapped = new DummyLastingFilterDirectoryReader(reader);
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