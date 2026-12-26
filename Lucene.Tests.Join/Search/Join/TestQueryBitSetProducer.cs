using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestQueryBitSetProducer : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Document());
        DirectoryReader reader = w.GetReader();

        QueryBitSetProducer producer = new QueryBitSetProducer(MatchNoDocsQuery.Instance);
        AssertNull(producer.GetBitSet(reader.Leaves[0]));
        AssertEquals(1, producer.cache.Count);

        producer = new QueryBitSetProducer(MatchAllDocsQuery.Instance);
        BitSet bitSet = producer.GetBitSet(reader.Leaves[0]);
        AssertEquals(1, bitSet.Length);
        AssertEquals(true, bitSet.Get(0));
        AssertEquals(1, producer.cache.Count);

        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestReaderNotSuitedForCaching()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Document());
        DirectoryReader reader = new DummyDirectoryReader(w.GetReader());

        QueryBitSetProducer producer = new QueryBitSetProducer(MatchNoDocsQuery.Instance);
        AssertNull(producer.GetBitSet(reader.Leaves[0]));
        AssertEquals(0, producer.cache.Count);

        producer = new QueryBitSetProducer(MatchAllDocsQuery.Instance);
        BitSet bitSet = producer.GetBitSet(reader.Leaves[0]);
        AssertEquals(1, bitSet.Length);
        AssertEquals(true, bitSet.Get(0));
        AssertEquals(0, producer.cache.Count);

        IOUtils.Dispose(reader, w, dir);
    }

    // a reader whose sole purpose is to not be cacheable
    private class DummyDirectoryReader : FilterDirectoryReader
    {
        public DummyDirectoryReader(DirectoryReader @in) : base(@in, new AnonymousSubReaderWrapper())
        {
        }

        private sealed class AnonymousSubReaderWrapper() : SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new AnonymousFilterLeafReader(reader);
            }

            private sealed class AnonymousFilterLeafReader(LeafReader reader) : FilterLeafReader(reader)
            {
                public override ICacheHelper CoreCacheHelper => null;

                public override ICacheHelper ReaderCacheHelper => null;
            }
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new DummyDirectoryReader(@in);
        }

        public override ICacheHelper ReaderCacheHelper => null;
    }
}
