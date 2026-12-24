using J2N;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestEarlyTermination : LuceneTestCase
{
    internal Lucene.Store.Directory dir;
    internal RandomIndexWriter writer;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        writer = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            writer.AddDocument(new Lucene.Document.Document());
            if (Rarely())
            {
                writer.Commit();
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void DoTestEarlyTermination()
    {
        int iters = AtLeast(5);
        IndexReader reader = writer.GetReader();
        for (int i = 0; i < iters; ++i)
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.Search(MatchAllDocsQuery.INSTANCE, new AnonymousCollectorManager());
        }

        reader.Dispose();
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal bool collectionTerminated = true;
        public override void Collect(int doc)
        {
            AssertFalse(collectionTerminated);
            if (Rarely())
            {
                collectionTerminated = true;
                throw new CollectionTerminatedException();
            }
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            if (Random().NextBoolean())
            {
                collectionTerminated = true;
                throw new CollectionTerminatedException();
            }
            else
            {
                collectionTerminated = false;
            }
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        public DummyVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }
}
