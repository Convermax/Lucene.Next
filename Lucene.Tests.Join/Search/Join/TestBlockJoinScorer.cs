using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestBlockJoinScorer : LuceneTestCase
{
    public virtual void TestScoreNone()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = /* retain doc id order */ NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        IList<Document> docs = new List<Document>();
        for (int i = 0; i < 10; i++)
        {
            docs.Clear();
            for (int j = 0; j < i; j++)
            {
                Document child = new Document();
                child.Add(NewStringField("value", JavaText.Format(j), Field.Store.Yes));
                docs.Add(child);
            }

            Document parentDoc = new Document();
            parentDoc.Add(NewStringField("docType", "parent", Field.Store.No));
            parentDoc.Add(NewStringField("value", JavaText.Format(i), Field.Store.Yes));
            docs.Add(parentDoc);
            w.AddDocuments(docs);
        }

        w.ForceMerge(1);

        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);

        // Create a filter that defines "parent" documents in the index - in this case resumes
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "parent")));
        CheckJoinIndex.Check(reader, parentsFilter);

        Query childQuery = MatchAllDocsQuery.Instance;
        ToParentBlockJoinQuery query = new ToParentBlockJoinQuery(childQuery, parentsFilter, ScoreMode.None);

        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), Lucene.Search.ScoreMode.TopScores, 1);
        LeafReaderContext context = searcher.IndexReader.Leaves[0];

        Scorer scorer = weight.GetScorer(context);
        BitSet bits = parentsFilter.GetBitSet(reader.Leaves[0]);
        int parent = 0;
        for (int i = 0; i < 9; i++)
        {
            parent = bits.NextSetBit(parent + 1);
            AssertEquals(parent, scorer.GetIterator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

        ScorerSupplier ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss.Get(long.MaxValue);
        scorer.SetMinCompetitiveScore(0F);
        parent = 0;
        for (int i = 0; i < 9; i++)
        {
            parent = bits.NextSetBit(parent + 1);
            AssertEquals(parent, scorer.GetIterator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

        ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss.Get(long.MaxValue);
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(0F));
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

        ss = weight.GetScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss.Get(long.MaxValue);
        AssertEquals(2, scorer.GetIterator().NextDoc());
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(0F));
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestScoreMax()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = /* retain doc id order */ NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
                foreach (string[][] values in Arrays.AsList(new string[][] { new string[] { "A", "B" }, new string[] { "A", "B", "C" } }, new string[][] { new string[] { "A" }, new string[] { "B" } }, new string[][] { new string[] { } }, new string[][] { new string[] { "A", "B", "C" }, new string[] { "A", "B", "C", "D" } }, new string[][] { new string[] { "B" } }, new string[][] { new string[] { "B", "C" }, new string[] { "A", "B" }, new string[] { "A", "C" } }))
                {
                    IList<Document> docs = new List<Document>();
                    foreach (string[] value in values)
                    {
                        Document childDoc = new Document();
                        childDoc.Add(NewStringField("type", "child", Field.Store.No));
                        foreach (string v in value)
                        {
                            childDoc.Add(NewStringField("value", v, Field.Store.No));
                        }

                        docs.Add(childDoc);
                    }

                    Document parentDoc = new Document();
                    parentDoc.Add(NewStringField("type", "parent", Field.Store.No));
                    docs.Add(parentDoc);

                    w.AddDocuments(docs);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);

                BooleanQuery childQuery = new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("value", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("value", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("value", "C"))), 3), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("value", "D"))), 4), Occur.Should).Build();
                IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
                ToParentBlockJoinQuery parentQuery = new ToParentBlockJoinQuery(childQuery, parentsFilter, ScoreMode.Max);

                Weight weight = searcher.CreateWeight(searcher.Rewrite(parentQuery), Lucene.Search.ScoreMode.TopScores, 1);
                ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss.Get(long.MaxValue);

                AssertEquals(2, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);

                AssertEquals(5, scorer.GetIterator().NextDoc());
                AssertEquals(2, scorer.Score(), 0);

                AssertEquals(10, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3 + 4, scorer.Score(), 0);

                AssertEquals(12, scorer.GetIterator().NextDoc());
                AssertEquals(1, scorer.Score(), 0);

                AssertEquals(16, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 3, scorer.Score(), 0);

                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

                ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss.Get(long.MaxValue);
                scorer.SetMinCompetitiveScore(6);

                AssertEquals(2, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);

                AssertEquals(10, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3 + 4, scorer.Score(), 0);

                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());

                ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss.Get(long.MaxValue);

                AssertEquals(2, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);

                scorer.SetMinCompetitiveScore(11);

                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }
}
