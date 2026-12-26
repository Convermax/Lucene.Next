using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Join;

public class TestParentChildrenBlockJoinQuery : LuceneTestCase
{
    public virtual void TestParentChildrenBlockJoin()
    {
        int numParentDocs = 8 + Random().NextInt(8);
        int maxChildDocsPerParent = 8 + Random().NextInt(8);

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < numParentDocs; i++)
        {
            int numChildDocs = Random().NextInt(maxChildDocsPerParent);
            IList<Document> docs = new List<Document>(numChildDocs + 1);
            for (int j = 0; j < numChildDocs; j++)
            {
                Document childDoc = new Document();
                childDoc.Add(new StringField("type", "child", Field.Store.No));
                childDoc.Add(new NumericDocValuesField("score", j + 1));
                docs.Add(childDoc);
            }

            Document parenDoc = new Document();
            parenDoc.Add(new StringField("type", "parent", Field.Store.No));
            parenDoc.Add(new NumericDocValuesField("num_child_docs", numChildDocs));
            docs.Add(parenDoc);
            writer.AddDocuments(docs);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();

        IndexSearcher searcher = NewSearcher(reader);
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        Query childQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("type", "child")), Occur.Filter).Add(TestJoinUtil.NumericDocValuesScoreQuery("score"), Occur.Should).Build();

        TopDocs parentDocs = searcher.Search(new TermQuery(new Term("type", "parent")), numParentDocs);
        AssertEquals(parentDocs.ScoreDocs.Length, numParentDocs);
        foreach (ScoreDoc parentScoreDoc in parentDocs.ScoreDocs)
        {
            LeafReaderContext leafReader = reader.Leaves[ReaderUtil.GetSubIndex(parentScoreDoc.Doc, reader.Leaves)];
            NumericDocValues numericDocValuesField = leafReader.Reader.GetNumericDocValues("num_child_docs");
            numericDocValuesField.Advance(parentScoreDoc.Doc - leafReader.DocBase);
            long expectedChildDocs = numericDocValuesField.LongValue;

            ParentChildrenBlockJoinQuery parentChildrenBlockJoinQuery = new ParentChildrenBlockJoinQuery(parentFilter, childQuery, parentScoreDoc.Doc);
            TopDocs topDocs = searcher.Search(parentChildrenBlockJoinQuery, maxChildDocsPerParent);
            AssertEquals(expectedChildDocs, topDocs.TotalHits.Value);
            if (expectedChildDocs > 0)
            {
                for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
                {
                    ScoreDoc childScoreDoc = topDocs.ScoreDocs[i];
                    AssertEquals((float)expectedChildDocs - i, childScoreDoc.Score, 0.0F);
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }
}
