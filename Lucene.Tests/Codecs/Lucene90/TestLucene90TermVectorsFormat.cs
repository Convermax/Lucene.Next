using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Codecs.Compressing.Dummy;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene90;

public class TestLucene90TermVectorsFormat : BaseTermVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }

    private class CountingPrefetchDirectory : FilterDirectory
    {
        private readonly AtomicInt32 counter;
        internal CountingPrefetchDirectory(Directory @in, AtomicInt32 counter) : base(@in)
        {
            this.counter = counter;
        }

        public override IndexInput OpenInput(string name, IOContext context)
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

        public override bool Prefetch(long offset, long length)
        {
            @in.Prefetch(offset, length);
            counter.IncrementAndGet();
            return true;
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
        using (Directory origDir = NewDirectory())
        {
            AtomicInt32 counter = new AtomicInt32();
            Directory dir = new CountingPrefetchDirectory(origDir, counter);
            using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig().SetCodec(codec)))
            {
                FieldType ft = new FieldType(TextField.TypeNotStored);
                ft.SetStoreTermVectors(true);
                for (int i = 0; i < 100; ++i)
                {
                    Document doc = new Document();
                    doc.Add(new Field("content", Convert.ToString(i), ft));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                TermVectors termVectors = reader.GetTermVectors();
                counter.Set(0);
                AssertEquals(0, counter.Get());
                termVectors.Prefetch(0);
                AssertEquals(1, counter.Get());
                termVectors.Prefetch(1);
                // This format has 2 docs per block, so the second prefetch is skipped
                AssertEquals(1, counter.Get());
                termVectors.Prefetch(15);
                AssertEquals(2, counter.Get());
                termVectors.Prefetch(14);
                // 14 is in the same block as 15, so the prefetch was skipped
                AssertEquals(2, counter.Get());
                // Already prefetched in the past, so skipped again
                termVectors.Prefetch(1);
                AssertEquals(2, counter.Get());
            }
        }
    }
}
