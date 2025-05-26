using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Codecs.Compressing.Dummy;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90StoredFieldsFormat : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }

    private class CountingPrefetchDirectory : FilterDirectory
    {
        private readonly AtomicInt32 counter;
        internal CountingPrefetchDirectory(Org.Apache.Lucene.Store.Directory @in, AtomicInt32 counter) : base(@in)
        {
            this.counter = counter;
        }

        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            return new CountingPrefetchIndexInput(base.OpenInput(name, context), counter);
        }
    }

    private class CountingPrefetchIndexInput : FilterIndexInput
    {
        private readonly AtomicInt32 counter;
        public CountingPrefetchIndexInput(IndexInput input, AtomicInt32 counter) : base(input.ToString(), input)
        {
            this.counter = counter;
        }

        public override void Prefetch(long offset, long length)
        {
            @in.Prefetch(offset, length);
            counter.IncrementAndGet();
        }

        public override IndexInput Clone()
        {
            return new CountingPrefetchIndexInput(@in.Clone(), counter);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return new CountingPrefetchIndexInput(@in.Slice(sliceDescription, offset, length), counter);
        }
    }

    public virtual void TestSkipRedundantPrefetches()
    {
        // Use the "dummy" codec, which has the same base class as Lucene90StoredFieldsFormat but allows
        // configuring the number of docs per chunk.
        Codec codec = new DummyCompressingCodec(1 << 10, 2, false, 16);
        using (Org.Apache.Lucene.Store.Directory origDir = NewDirectory())
        {
            AtomicInt32 counter = new AtomicInt32();
            Org.Apache.Lucene.Store.Directory dir = new CountingPrefetchDirectory(origDir, counter);
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(codec)))
            {
                for (int i = 0; i < 100; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StoredField("content", TestUtil.RandomSimpleString(Random())));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                StoredFields storedFields = reader.StoredFields();
                counter.Set(0);
                AssertEquals(0, counter.Get());
                storedFields.Prefetch(0);
                AssertEquals(1, counter.Get());
                storedFields.Prefetch(1);
                // This format has 2 docs per block, so the second prefetch is skipped
                AssertEquals(1, counter.Get());
                storedFields.Prefetch(15);
                AssertEquals(2, counter.Get());
                storedFields.Prefetch(14);
                // 14 is in the same block as 15, so the prefetch was skipped
                AssertEquals(2, counter.Get());
                // Already prefetched in the past, so skipped again
                storedFields.Prefetch(1);
                AssertEquals(2, counter.Get());
            }
        }
    }
}