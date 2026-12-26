using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestMultiSliceMerge : LuceneTestCase
{
    internal Directory dir1;
    internal Directory dir2;
    internal IndexReader reader1;
    internal IndexReader reader2;
    public override void SetUp()
    {
        base.SetUp();
        dir1 = NewDirectory();
        dir2 = NewDirectory();
        Random random = Random();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter iw1 = new RandomIndexWriter(Random(), dir1, iwc);
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.No));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.No));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw1.AddDocument(doc);
            if (random.NextBoolean())
            {
                iw1.GetReader().Dispose();
            }
        }

        reader1 = iw1.GetReader();
        iw1.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig();
        iwc1.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter iw2 = new RandomIndexWriter(Random(), dir2, iwc1);
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.No));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.No));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw2.AddDocument(doc);
            if (random.NextBoolean())
            {
                iw2.Commit();
            }
        }

        reader2 = iw2.GetReader();
        iw2.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestMultipleSlicesOfSameIndexSearcher()
    {
        Executor executor1 = WrapperUtils.Create((runnable) => runnable());
        Executor executor2 = WrapperUtils.Create((runnable) => runnable());
        IndexSearcher[] searchers = new IndexSearcher[]
        {
            new IndexSearcher(reader1, executor1),
            new IndexSearcher(reader2, executor2)
        };
        Query query = MatchAllDocsQuery.Instance;
        TopDocs topDocs1 = searchers[0].Search(query, int.MaxValue);
        TopDocs topDocs2 = searchers[1].Search(query, int.MaxValue);
        CheckHits.CheckEqual(query, topDocs1.ScoreDocs, topDocs2.ScoreDocs);
    }

    public virtual void TestMultipleSlicesOfMultipleIndexSearchers()
    {
        Executor executor1 = WrapperUtils.Create((runnable) => runnable());
        Executor executor2 = WrapperUtils.Create((runnable) => runnable());
        IndexSearcher[] searchers = new IndexSearcher[]
        {
            new IndexSearcher(reader1, executor1),
            new IndexSearcher(reader2, executor2)
        };
        Query query = MatchAllDocsQuery.Instance;
        TopDocs topDocs1 = searchers[0].Search(query, int.MaxValue);
        TopDocs topDocs2 = searchers[1].Search(query, int.MaxValue);
        AssertEquals(topDocs1.ScoreDocs.Length, topDocs2.ScoreDocs.Length);
        for (int i = 0; i < topDocs1.ScoreDocs.Length; i++)
        {
            topDocs1.ScoreDocs[i].ShardIndex = 0;
            topDocs2.ScoreDocs[i].ShardIndex = 1;
        }

        TopDocs[] shardHits = new[]
        {
            topDocs1,
            topDocs2
        };
        TopDocs mergedHits1 = TopDocs.Merge(0, topDocs1.ScoreDocs.Length, shardHits);
        TopDocs mergedHits2 = TopDocs.Merge(0, topDocs1.ScoreDocs.Length, shardHits);
        CheckHits.CheckEqual(query, mergedHits1.ScoreDocs, mergedHits2.ScoreDocs);
    }
}
