using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search;

public class TestWANDScorer : LuceneTestCase
{
    public virtual void TestScalingFactor()
    {
        DoTestScalingFactor(1);
        DoTestScalingFactor(2);
        DoTestScalingFactor(MathUtils.NextDown(1F));
        DoTestScalingFactor(MathUtils.NextUp(1F));
        DoTestScalingFactor(float.Epsilon);
        DoTestScalingFactor(MathUtils.NextUp(float.Epsilon));
        DoTestScalingFactor(float.MaxValue);
        DoTestScalingFactor(MathUtils.NextDown(float.MaxValue));
        AssertEquals(WANDScorer.ScalingFactor(float.Epsilon) + 1, WANDScorer.ScalingFactor(0));
        AssertEquals(WANDScorer.ScalingFactor(float.MaxValue) - 1, WANDScorer.ScalingFactor(float.PositiveInfinity));
        // Greater scores produce lower scaling factors
        AssertTrue(WANDScorer.ScalingFactor(1F) > WANDScorer.ScalingFactor(10F));
        AssertTrue(WANDScorer.ScalingFactor(float.MaxValue) > WANDScorer.ScalingFactor(float.PositiveInfinity));
        AssertTrue(WANDScorer.ScalingFactor(0F) > WANDScorer.ScalingFactor(float.Epsilon));
    }

    private void DoTestScalingFactor(float f)
    {
        int scalingFactor = WANDScorer.ScalingFactor(f);
        float scaled = MathUtils.Scalb(f, scalingFactor);
        AssertThat(scaled, GreaterThanOrEqualTo((float)(1 << (WANDScorer.FloatMantissaBits - 1))));
        AssertThat(scaled, LessThan((float)(1 << WANDScorer.FloatMantissaBits)));
    }

    public virtual void TestScaleMaxScore()
    {
        AssertEquals(1 << (WANDScorer.FloatMantissaBits - 1), WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor(32F)));
        AssertEquals(1, WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor((float)Math.ScaleB(1F, 60))));
        AssertEquals(1, WANDScorer.ScaleMaxScore(32F, WANDScorer.ScalingFactor(float.PositiveInfinity)));
    }

    private Query MaybeWrap(Query query)
    {
        if (Random().NextBoolean())
        {
            query = new BlockScoreQueryWrapper(query, TestUtil.NextInt(Random(), 2, 8));
            query = new AssertingQuery(Random(), query);
        }

        return query;
    }

    public virtual void TestBasics()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
        {
            Document doc = new Document();
            foreach (string value in values)
            {
                doc.Add(new StringField("foo", value, Field.Store.No));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.Should).Build(), Random().NextBoolean());
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
        ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        Scorer scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1 + 3, scorer.Score(), 0);
        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(5, scorer.GetIterator().NextDoc());
        AssertEquals(1 + 3, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(4);
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1 + 3, scorer.Score(), 0);
        AssertEquals(5, scorer.GetIterator().NextDoc());
        AssertEquals(1 + 3, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        scorer.SetMinCompetitiveScore(10);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        //  test a filtered disjunction
        query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.Filter).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(5, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(2);
        AssertEquals(3, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        // Now test a filtered disjunction with a MustNot
        query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.MustNot).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetIterator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetIterator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(3);
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(2 + 1, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatch()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
                ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                AssertEquals(5, scorer.GetIterator().NextDoc());
                AssertEquals(1 + 3, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
                ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(4);
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                AssertEquals(5, scorer.GetIterator().NextDoc());
                AssertEquals(1 + 3, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
                ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                scorer.SetMinCompetitiveScore(10);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatchAndTailSizeCondition()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B", "B" }, new string[] { "B", "C" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "A")), Occur.Should).Add(new TermQuery(new Term("foo", "B")), Occur.Should).Add(new TermQuery(new Term("foo", "C")), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
                ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(0, scorer.GetIterator().NextDoc());
                scorer.SetMinCompetitiveScore(scorer.Score());
                AssertEquals(3, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithDisjunctionAndMinShouldMatchAndNonScoringMode()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean());
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.CompleteNoScores, 1).GetScorer(searcher.IndexReader.Leaves[0]);
                AssertEquals(0, scorer.GetIterator().NextDoc());
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(5, scorer.GetIterator().NextDoc());
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMinShouldMatch()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B" }, new string[] { "C", "D" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.Filter).Build();
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
                ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                Scorer scorer = ss[long.MaxValue];
                AssertEquals(1, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 4, scorer.Score(), 0);
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
                ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(2 + 1 + 4);
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMinShouldMatchAndNonScoringMode()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B" }, new string[] { "C", "D" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.Filter).Build();
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopDocs, 1).GetScorer(searcher.IndexReader.Leaves[0]);
                AssertEquals(1, scorer.GetIterator().NextDoc());
                AssertEquals(3, scorer.GetIterator().NextDoc());
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMustNotAndMinShouldMatch()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B", "D" }, new string[] { "C", "D" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.MustNot).Build();
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TopScores, 1);
                Scorer scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
                AssertEquals(0, scorer.GetIterator().NextDoc());
                AssertEquals(2 + 1, scorer.Score(), 0);
                AssertEquals(4, scorer.GetIterator().NextDoc());
                AssertEquals(1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
                ScorerSupplier ss = weight.GetScorerSupplier(searcher.IndexReader.Leaves[0]);
                ss.SetTopLevelScoringClause();
                scorer = ss[long.MaxValue];
                scorer.SetMinCompetitiveScore(4);
                AssertEquals(4, scorer.GetIterator().NextDoc());
                AssertEquals(1 + 4, scorer.Score(), 0);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestBasicsWithFilteredDisjunctionAndMustNotAndMinShouldMatchAndNonScoringMode()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in Arrays.AsList(new string[] { "A", "B" }, new string[] { "A", "C", "D" }, new string[] { }, new string[] { "A", "B", "C", "D" }, new string[] { "B", "D" }, new string[] { "C", "D" }))
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new WANDScorerQuery(new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "D"))), 4), Occur.Should).SetMinimumNumberShouldMatch(2).Build(), Random().NextBoolean()), Occur.Must).Add(new TermQuery(new Term("foo", "C")), Occur.MustNot).Build();
                Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.CompleteNoScores, 1).GetScorer(searcher.IndexReader.Leaves[0]);
                AssertEquals(0, scorer.GetIterator().NextDoc());
                AssertEquals(4, scorer.GetIterator().NextDoc());
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
            }
        }
    }

    public virtual void TestRandom()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.No));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 10; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new TermQuery(new Term("foo", Convert.ToString(start + i)))), Occur.Should);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.Filter).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Degenerate case: all clauses produce a score of 0.
    /// </summary>
    public virtual void TestRandomWithZeroScores()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.No));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 100; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", Convert.ToString(start + i)))), 0F)), Occur.Should);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.Filter).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test the case when some clauses produce infinite max scores.
    ///
    /// <p>TODO: incredibly slow
    /// </summary>
    [Nightly]
    public virtual void TestRandomWithInfiniteMaxScore()
    {
        DoTestRandomSpecialMaxScore(float.PositiveInfinity);
    }

    /// <summary>
    /// Test the case when some clauses produce finite max scores, but their sum overflows.
    ///
    /// <p>TODO: incredibly slow
    /// </summary>
    [Nightly]
    public virtual void TestRandomWithMaxScoreOverflow()
    {
        DoTestRandomSpecialMaxScore(float.MaxValue);
    }

    private void DoTestRandomSpecialMaxScore(float maxScore)
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.No));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        for (int iter = 0; iter < 100; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                Query subquery = new TermQuery(new Term("foo", Convert.ToString(start + i)));
                if (Random().NextBoolean())
                {
                    subquery = new MaxScoreWrapperQuery(subquery, numDocs / TestUtil.NextInt(Random(), 1, 100), maxScore);
                }

                builder.Add(subquery, Occur.Should);
            }

            Query query = new WANDScorerQuery(builder.Build(), Random().NextBoolean());
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.Filter).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test advanceShallow when WAND is nested inside a conjunction with BlockScoreQueryWrapper.
    /// </summary>
    public virtual void TestRandomNestedWAND()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Field.Store.No));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // turn off concurrent search to avoid Random object used across threads resulting into
        // RuntimeException, as WANDScorerQuery#createWeight has reference to this searcher,
        // but will be called during searching
        IndexSearcher searcher = NewSearcher(reader, true, true, false);

        for (int iter = 0; iter < 10; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new TermQuery(new Term("foo", Convert.ToString(start + i)))), Occur.Should);
            }

            Query wandQuery = new WANDScorerQuery(builder.Build(), Random().NextBoolean());

            int blockLength = TestUtil.NextInt(Random(), 2, 16);
            Query wrappedWand = new BlockScoreQueryWrapper(wandQuery, blockLength);

            int filterTerm = Random().NextInt(30);
            Query nestedQuery = new BooleanQuery.Builder().Add(wrappedWand, Occur.Must).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.Must).Build();

            CheckHits.CheckTopScores(Random(), nestedQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private class MaxScoreWrapperScorer : FilterScorer
    {
        private readonly int maxRange;
        private readonly float maxScore;
        private int lastShallowTarget = -1;
        internal MaxScoreWrapperScorer(Scorer scorer, int maxRange, float maxScore) : base(scorer)
        {
            this.maxRange = maxRange;
            this.maxScore = maxScore;
        }

        public override int AdvanceShallow(int target)
        {
            lastShallowTarget = target;
            return @in.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            if (upTo - Math.Max(DocID, lastShallowTarget) >= maxRange)
            {
                return maxScore;
            }

            return @in.GetMaxScore(upTo);
        }
    }

    private class MaxScoreWrapperQuery : Query
    {
        private readonly Query query;
        private readonly int maxRange;
        private readonly float maxScore;
        /// <summary>
        /// If asked for the maximum score over a range of doc IDs that is greater than or equal to
        /// maxRange, this query will return the provided maxScore.
        /// </summary>
        internal MaxScoreWrapperQuery(Query query, int maxRange, float maxScore)
        {
            this.query = query;
            this.maxRange = maxRange;
            this.maxScore = maxScore;
        }

        public override string ToString(string field)
        {
            return query.ToString(field);
        }

        public override bool Equals(Query obj)
        {
            if (SameClassAs(obj) == false)
            {
                return false;
            }

            MaxScoreWrapperQuery that = (MaxScoreWrapperQuery)obj;
            return query.Equals(that.query) && maxRange == that.maxRange && maxScore == that.maxScore;
        }

        public override int GetHashCode()
        {
            int hash = ClassHash;
            hash = 31 * hash + query.GetHashCode();
            hash = 31 * hash + maxRange.GetHashCode();
            hash = 31 * hash + maxScore.GetHashCode();
            return hash;
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query rewritten = query.Rewrite(indexSearcher);
            if (rewritten != query)
            {
                return new MaxScoreWrapperQuery(rewritten, maxRange, maxScore);
            }

            return base.Rewrite(indexSearcher);
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            var weight = query.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(this, weight);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                return new MaxScoreWrapperScorer(supplier[leadCost], this.pclass.maxRange, this.pclass.maxScore);
            }

            public override long Cost => supplier.Cost;

            private readonly MaxScoreWrapperQuery pclass;
            private readonly ScorerSupplier supplier;
            public AnonymousScorerSupplier(MaxScoreWrapperQuery pclass, ScorerSupplier supplier)
            {
                this.pclass = pclass;
                this.supplier = supplier;
            }
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                ScorerSupplier supplier = weight.GetScorerSupplier(context);
                if (supplier == null)
                {
                    return null;
                }

                return new AnonymousScorerSupplier(pclass, supplier);
            }

            private readonly Weight weight;
            private readonly MaxScoreWrapperQuery pclass;
            public AnonymousFilterWeight(MaxScoreWrapperQuery pclass, Weight weight) : base(weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }
    }

    private class WANDScorerQuery : Query
    {
        private readonly BooleanQuery query;
        private readonly bool doBlocks;
        internal WANDScorerQuery(BooleanQuery query, bool doBlocks)
        {
            if (Asserts.Enabled && !(query.Clauses.Count == query.GetClauses(Occur.Should).Count))
                throw new InvalidOperationException("This test utility query is only used to create WANDScorer for disjunctions.");
            this.query = query;
            this.doBlocks = doBlocks;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(query, this, searcher, scoreMode, boost);
        }

        private sealed class AnonymousWeight : Weight
        {
            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                // no-ops
                return null;
            }

            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                BooleanWeight weight = (BooleanWeight)this.pclass.query.CreateWeight(searcher, scoreMode, boost);
                IList<Scorer> optionalScorers = weight.weightedClauses.Stream().Map((wc) => wc.weight).Map((w) =>
                {
                    try
                    {
                        return w.GetScorerSupplier(context);
                    }
                    catch (IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                }).Filter(Objects.NonNull).Map((ss) =>
                {
                    try
                    {
                        return ss[long.MaxValue];
                    }
                    catch (IOException e)
                    {
                        throw new InvalidOperationException(nameof(IOException), e);
                    }
                }).ToList();
                Scorer scorer;
                if (optionalScorers.Count > 0)
                {
                    scorer = new WANDScorer(optionalScorers, this.pclass.query.MinimumNumberShouldMatch, scoreMode, this.pclass.doBlocks ? long.MaxValue : 0L);
                }
                else
                {
                    scorer = weight.GetScorer(context);
                    if (scorer == null)
                        return null;
                }

                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            private readonly WANDScorerQuery pclass;
            private readonly IndexSearcher searcher;
            private readonly ScoreMode scoreMode;
            private readonly float boost;
            public AnonymousWeight(Query query, WANDScorerQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
            {
                this.pclass = pclass;
                this.searcher = searcher;
                this.scoreMode = scoreMode;
                this.boost = boost;
            }
        }

        public override string ToString(string field)
        {
            return "WANDScorerQuery";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && query.Equals(((TestWANDScorer.WANDScorerQuery)other).query);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash + query.GetHashCode();
        }
    }
}
