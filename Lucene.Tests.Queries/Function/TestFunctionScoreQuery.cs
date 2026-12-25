using Lucene.Codecs.Lucene90;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Function;

public class TestFunctionScoreQuery : FunctionTestSetup
{
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    [BeforeClass]
    public static void BeforeClass()
    {
        CreateIndex(true);
        reader = DirectoryReader.Open(dir);
        searcher = new IndexSearcher(reader);
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
    }

    public virtual void TestEqualities()
    {
        Query q1 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "a")), DoubleValuesSource.Constant(1));
        Query q2 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "b")), DoubleValuesSource.Constant(1));
        Query q3 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "b")), DoubleValuesSource.Constant(2));
        Query q4 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "b")), DoubleValuesSource.Constant(2));
        QueryUtils.Check(q1);
        QueryUtils.CheckUnequal(q1, q3);
        QueryUtils.CheckUnequal(q1, q2);
        QueryUtils.CheckUnequal(q2, q3);
        QueryUtils.CheckEqual(q3, q4);
        Query bq1 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TextFieldName, "a")), DoubleValuesSource.Constant(2));
        QueryUtils.Check(bq1);
        Query bq2 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TextFieldName, "a")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckUnequal(bq1, bq2);
        Query bq3 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TextFieldName, "b")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckUnequal(bq1, bq3);
        QueryUtils.CheckUnequal(bq2, bq3);
        Query bq4 = FunctionScoreQuery.BoostByValue(new TermQuery(new Term(TextFieldName, "b")), DoubleValuesSource.Constant(4));
        QueryUtils.CheckEqual(bq3, bq4);
        Query qq1 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TextFieldName, "a")), new TermQuery(new Term(TextFieldName, "z")), 0.1F);
        QueryUtils.Check(qq1);
        Query qq2 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TextFieldName, "a")), new TermQuery(new Term(TextFieldName, "z")), 0.2F);
        QueryUtils.CheckUnequal(qq1, qq2);
        Query qq3 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TextFieldName, "b")), new TermQuery(new Term(TextFieldName, "z")), 0.1F);
        QueryUtils.CheckUnequal(qq1, qq3);
        QueryUtils.CheckUnequal(qq2, qq3);
        Query qq4 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TextFieldName, "a")), new TermQuery(new Term(TextFieldName, "zz")), 0.1F);
        QueryUtils.CheckUnequal(qq1, qq4);
        QueryUtils.CheckUnequal(qq2, qq4);
        QueryUtils.CheckUnequal(qq3, qq4);
        Query qq5 = FunctionScoreQuery.BoostByQuery(new TermQuery(new Term(TextFieldName, "a")), new TermQuery(new Term(TextFieldName, "z")), 0.1F);
        QueryUtils.CheckEqual(qq1, qq5);
    }

    // FunctionQuery equivalent
    public virtual void TestSimpleSourceScore()
    {
        FunctionScoreQuery q = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "first")), DoubleValuesSource.FromIntField(IntFieldName));
        QueryUtils.Check(Random(), q, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            4,
            7,
            9
        };
        TopDocs docs = searcher.Search(q, 4);
        AssertEquals(expectedDocs.Length, docs.totalHits.value);
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(docs.scoreDocs[i].doc, expectedDocs[i]);
        }
    }

    // CustomScoreQuery and BoostedQuery equivalent
    public virtual void TestScoreModifyingSource()
    {
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term(TextFieldName, "first")), Occur.Should).Add(new TermQuery(new Term(TextFieldName, "text")), Occur.Should).Build();
        TopDocs plain = searcher.Search(bq, 1);
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByValue(bq, DoubleValuesSource.FromIntField("iii"));
        QueryUtils.Check(Random(), fq, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            4,
            7,
            9,
            8,
            12
        };
        TopDocs docs = searcher.Search(fq, 5);
        AssertEquals(plain.totalHits.value, docs.totalHits.value);
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], docs.scoreDocs[i].doc);
        }

        Explanation expl = searcher.Explain(fq, 4);
        AssertTrue(expl.ToString().Contains("first"));
        AssertTrue(expl.ToString().Contains("iii"));
    }

    // BoostingQuery equivalent
    public virtual void TestCombiningMultipleQueryScores()
    {
        TermQuery q = new TermQuery(new Term(TextFieldName, "text"));
        TopDocs plain = searcher.Search(q, 1);
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByQuery(q, new TermQuery(new Term(TextFieldName, "rechecking")), 100F);
        QueryUtils.Check(Random(), fq, searcher, Rarely());
        int[] expectedDocs = new int[]
        {
            6,
            1,
            0,
            2,
            8
        };
        TopDocs docs = searcher.Search(fq, 20);
        AssertEquals(plain.totalHits.value, docs.totalHits.value);
        for (int i = 0; i < expectedDocs.Length; i++)
        {
            AssertEquals(expectedDocs[i], docs.scoreDocs[i].doc);
        }

        Explanation expl = searcher.Explain(fq, 6);
        AssertTrue(expl.ToString().Contains("rechecking"));
        AssertTrue(expl.ToString().Contains("text"));
    }

    // check boosts with non-distributive score source
    public virtual void TestBoostsAreAppliedLast()
    {
        // Replaces JavascriptCompiler.Compile("ln(score + 4)") because lucene/expressions is not ported.
        Query q1 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "text")), LogScorePlusFourValuesSource.Instance);
        TopDocs plain = searcher.Search(q1, 5);
        Query boosted = new BoostQuery(q1, 2);
        TopDocs afterboost = searcher.Search(boosted, 5);
        AssertEquals(plain.totalHits.value, afterboost.totalHits.value);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(plain.scoreDocs[i].doc, afterboost.scoreDocs[i].doc);
            AssertEquals(plain.scoreDocs[i].score, afterboost.scoreDocs[i].score / 2, 0.0001);
        }
    }

    public virtual void TestTruncateNegativeScores()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", -2));
        w.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.Instance, DoubleValuesSource.FromLongField("foo"));
        QueryUtils.Check(Random(), q, searcher);
        Explanation expl = searcher.Explain(q, 0);
        AssertEquals(0, expl.GetValue().DoubleValue(), 0F);
        AssertTrue(expl.ToString(), expl.GetDetails()[0].GetDescription().Contains("truncated score"));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNaN()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("foo", BitConverter.DoubleToInt64Bits(double.NaN)));
        w.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.Instance, DoubleValuesSource.FromDoubleField("foo"));
        QueryUtils.Check(Random(), q, searcher);
        Explanation expl = searcher.Explain(q, 0);
        AssertEquals(0, expl.GetValue().DoubleValue(), 0F);
        AssertTrue(expl.ToString(), expl.GetDetails()[0].GetDescription().Contains("NaN is an illegal score"));
        reader.Dispose();
        dir.Dispose();
    }

    // check access to the score source of a functionScoreQuery
    public virtual void TestAccessToValueSource()
    {
        FunctionScoreQuery q1 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "a")), DoubleValuesSource.Constant(31));
        Query q2 = new FunctionScoreQuery(q1.GetWrappedQuery(), q1.GetSource());
        QueryUtils.Check(q2);
        QueryUtils.CheckEqual(q2, q1);
        FunctionScoreQuery q3 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "first")), DoubleValuesSource.FromIntField(IntFieldName));
        Query q4 = new FunctionScoreQuery(q3.GetWrappedQuery(), q3.GetSource());
        QueryUtils.CheckEqual(q3, q4);
        // Replaces JavascriptCompiler.Compile("ln(score + 4)") because lucene/expressions is not ported.
        FunctionScoreQuery q5 = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "text")), LogScorePlusFourValuesSource.Instance);
        Query q6 = new FunctionScoreQuery(q5.GetWrappedQuery(), q5.GetSource());
        QueryUtils.CheckEqual(q5, q6);
    }

    public virtual void TestScoreMode()
    {
        // Value Source doesn't need scores
        AssertInnerScoreMode(ScoreMode.CompleteNoScores, ScoreMode.Complete, DoubleValuesSource.FromDoubleField("foo"));
        AssertInnerScoreMode(ScoreMode.CompleteNoScores, ScoreMode.CompleteNoScores, DoubleValuesSource.FromDoubleField("foo"));
        AssertInnerScoreMode(ScoreMode.CompleteNoScores, ScoreMode.TopScores, DoubleValuesSource.FromDoubleField("foo"));
        // Value Source needs scores
        AssertInnerScoreMode(ScoreMode.Complete, ScoreMode.Complete, DoubleValuesSource.Scores);
        AssertInnerScoreMode(ScoreMode.CompleteNoScores, ScoreMode.CompleteNoScores, DoubleValuesSource.Scores);
        AssertInnerScoreMode(ScoreMode.Complete, ScoreMode.TopScores, DoubleValuesSource.Scores);
    }

    private void AssertInnerScoreMode(ScoreMode expectedScoreMode, ScoreMode inputScoreMode, DoubleValuesSource valueSource)
    {
        ScoreMode[] scoreModeInWeight = new ScoreMode[1];
        Query innerQ = new AnonymousTermQuery(new Term(TextFieldName, "a"), scoreModeInWeight);
        FunctionScoreQuery fq = new FunctionScoreQuery(innerQ, valueSource);
        fq.CreateWeight(searcher, inputScoreMode, 1F);
        AssertEquals(expectedScoreMode, scoreModeInWeight[0]);
    }

    private sealed class AnonymousTermQuery : TermQuery
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            scoreModeInWeight[0] = scoreMode;
            return base.CreateWeight(searcher, scoreMode, boost);
        }

        private readonly ScoreMode[] scoreModeInWeight;
        public AnonymousTermQuery(Term t, ScoreMode[] scoreModeInWeight) : base(t)
        {
            this.scoreModeInWeight = scoreModeInWeight;
        }
    }

    /// <summary>
    /// The FunctionScoreQuery's Scorer score() is going to be called twice for the same doc.
    /// </summary>
    public virtual void TestScoreCalledTwice()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            IndexWriter indexWriter = new IndexWriter(dir, conf);
            Document doc = new Document();
            doc.Add(new TextField("ExampleText", "periodic function", Field.Store.No));
            doc.Add(new TextField("ExampleText", "plot of the original function", Field.Store.No));
            indexWriter.AddDocument(doc);
            indexWriter.Commit();
            indexWriter.Dispose();
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                Query q = new TermQuery(new Term("ExampleText", "function"));
                q = FunctionScoreQuery.BoostByQuery(q, new PhraseQuery(1, "ExampleText", "function", "plot"), 2);
                q = FunctionScoreQuery.BoostByValue(q, DoubleValuesSource.Scores);
                AssertEquals(1, new IndexSearcher(reader).Search(q, 10).totalHits.value);
            }
        }
    }

    // Weight#count is delegated to the inner weight
    public virtual void TestQueryMatchesCount()
    {
        TermQuery query = new TermQuery(new Term(TextFieldName, "first"));
        FunctionScoreQuery fq = FunctionScoreQuery.BoostByValue(query, DoubleValuesSource.FromIntField("iii"));
        int searchCount = searcher.Count(fq);
        Weight weight = searcher.CreateWeight(fq, ScoreMode.Complete, 1);
        int weightCount = 0;
        foreach (LeafReaderContext leafReaderContext in reader.Leaves())
        {
            weightCount += weight.Count(leafReaderContext);
        }

        AssertEquals(searchCount, weightCount);
    }

    public virtual void TestMaxScoreDelegationWithDocValuesSkipper()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 500; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "test doc", Field.Store.No));
                    doc.Add(new NumericDocValuesField("val", i * 10));
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                DoubleValuesSource valueSource = DoubleValuesSource.FromLongField("val");
                Query q = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "test")), valueSource);

                Weight weight = searcher.CreateWeight(q, ScoreMode.TopScores, 1F);
                LeafReaderContext ctx = reader.Leaves()[0];
                var scorerSupplier = weight.ScorerSupplier(ctx);
                AssertNotNull(scorerSupplier);
                var scorer = scorerSupplier.Get(long.MaxValue);
                AssertNotNull(scorer);

                int maxDoc = ctx.Reader().MaxDoc();
                int shallowEnd = scorer.AdvanceShallow(0);
                AssertTrue(shallowEnd >= 0);

                float maxScore = scorer.GetMaxScore(maxDoc);
                if (ctx.Reader().GetDocValuesSkipper("val") != null)
                {
                    AssertFalse(Float.IsInfinite(maxScore));
                    AssertTrue(maxScore >= 5000F);
                }
                else
                {
                    AssertTrue(Float.IsInfinite(maxScore));
                }
            }
        }
    }

    public virtual void TestMaxScorePruningTopDocs()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 200; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "prune search", Field.Store.No));
                    doc.Add(new NumericDocValuesField("score_val", i));
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query baseQuery = new TermQuery(new Term(TextFieldName, "prune"));
                DoubleValuesSource valSource = DoubleValuesSource.FromLongField("score_val");
                Query scriptQuery = new FunctionScoreQuery(baseQuery, valSource);

                TopDocs topDocs = searcher.Search(scriptQuery, 5);
                AssertEquals(5, topDocs.scoreDocs.Length);
                // Highest numeric values (200, 199, 198, 197, 196) must be returned
                AssertTrue(topDocs.scoreDocs[0].score >= 196F);
            }
        }
    }

    public virtual void TestMaxScoreIsUpperBoundWithDocValuesSkipper()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            conf.SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
            conf.SetMergePolicy(NewLogMergePolicy());
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 0; i < 512; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "skipper", Field.Store.No));
                    doc.Add(NumericDocValuesField.IndexedField("val", i - 256)); // -256..255
                    indexWriter.AddDocument(doc);
                }

                indexWriter.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query q = new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "skipper")), DoubleValuesSource.FromLongField("val"));
                Weight weight = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.TopScores, 2F);
                LeafReaderContext ctx = reader.Leaves()[0];
                AssertNotNull(ctx.Reader().GetDocValuesSkipper("val"));
                Scorer scorer = weight.Scorer(ctx);
                DocIdSetIterator iterator = scorer.GetEnumerator();
                for (int docID = iterator.NextDoc(); docID != DocIdSetIterator.NoMoreDocs; docID = iterator.NextDoc())
                {
                    int upTo = scorer.AdvanceShallow(docID);
                    float maxScore = scorer.GetMaxScore(upTo);
                    float score = scorer.Score();
                    AssertTrue("doc=" + docID + " score=" + JavaText.Format(score) + " maxScore=" + JavaText.Format(maxScore), score <= maxScore);
                }
            }
        }
    }

    public virtual void TestMaxScorePruningWithDocValuesSkipper()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            conf.SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
            conf.SetMergePolicy(NewLogMergePolicy());
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 0; i < 2000; i++)
                {
                    Document doc1 = new Document();
                    doc1.Add(new TextField(TextFieldName, "common", Field.Store.No));
                    indexWriter.AddDocument(doc1);
                }
                // the best hit comes last
                Document doc = new Document();
                doc.Add(new TextField(TextFieldName, "rare", Field.Store.No));
                doc.Add(NumericDocValuesField.IndexedField("val", 1_000_000));
                indexWriter.AddDocument(doc);
                indexWriter.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query q = new BooleanQuery.Builder().Add(new FunctionScoreQuery(new TermQuery(new Term(TextFieldName, "rare")), DoubleValuesSource.FromLongField("val")), Occur.Should).Add(new TermQuery(new Term(TextFieldName, "common")), Occur.Should).Build();

                // more hits than the total hits threshold, so that non-competitive hits get skipped
                TopDocs topDocs = searcher.Search(q, 10);
                TopDocs exhaustive = searcher.Search(q, new TopScoreDocCollectorManager(10, int.MaxValue));
                AssertEquals(2000, exhaustive.scoreDocs[0].doc);
                AssertEquals(exhaustive.scoreDocs[0].doc, topDocs.scoreDocs[0].doc);
                AssertEquals(exhaustive.scoreDocs[0].score, topDocs.scoreDocs[0].score, 0F);
            }
        }
    }

    public virtual void TestMaxScoreMonotonicDecreasingFunction()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "decreasing", Field.Store.No));
                    doc.Add(new NumericDocValuesField("val", i * 10)); // 10..1000
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query baseQuery = new TermQuery(new Term(TextFieldName, "decreasing"));
                // Monotonically decreasing function: f(x) = 10000.0 / x (Monotonicity.DECREASING)
                DoubleValuesSource valSource = DoubleValuesSource.FromField("val", (v) => 10000.0 / v, DoubleValuesSource.Monotonicity.Decreasing);
                Query scriptQuery = new FunctionScoreQuery(baseQuery, valSource);

                LeafReaderContext ctx = reader.Leaves()[0];
                Weight weight = scriptQuery.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                ScorerSupplier supplier = weight.ScorerSupplier(ctx);
                AssertNotNull(supplier);
                Scorer scorer = supplier.Get(long.MaxValue);

                int maxDoc = ctx.Reader().MaxDoc();
                scorer.AdvanceShallow(0);
                float maxScore = scorer.GetMaxScore(maxDoc);

                if (ctx.Reader().GetDocValuesSkipper("val") != null)
                {
                    // Minimum raw value (10) produces max score: 10000 / 10 = 1000.0
                    AssertFalse(Float.IsInfinite(maxScore));
                    AssertTrue("Expected maxScore >= 1000f but got " + JavaText.Format(maxScore), maxScore >= 1000F);
                }
            }
        }
    }

    public virtual void TestCustomHomemadeIncreasingAndDecreasingFunction()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "custom test", Field.Store.No));
                    doc.Add(new NumericDocValuesField("val", i * 5)); // 5..500
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query baseQuery = new TermQuery(new Term(TextFieldName, "custom"));

                // Homemade custom DoubleValuesSource class: f(x) = sqrt(x) [Increasing]
                DoubleValuesSource customIncreasing = new AnonymousDoubleValuesSource();

                Query q = new FunctionScoreQuery(baseQuery, customIncreasing);
                LeafReaderContext ctx = reader.Leaves()[0];
                Weight weight = q.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                ScorerSupplier supplier = weight.ScorerSupplier(ctx);
                AssertNotNull(supplier);
                Scorer scorer = supplier.Get(long.MaxValue);
                scorer.AdvanceShallow(0);
                float maxScore = scorer.GetMaxScore(ctx.Reader().MaxDoc());

                if (ctx.Reader().GetDocValuesSkipper("val") != null)
                {
                    // Raw max is 500, sqrt(500) ~ 22.36
                    AssertFalse(Float.IsInfinite(maxScore));
                    AssertTrue(maxScore >= 22.3F);
                }
            }
        }
    }

    private sealed class AnonymousDoubleValuesSource() : DoubleValuesSource
    {
        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            DoubleValues @in = DoubleValuesSource.FromLongField("val").GetValues(ctx, scores);
            return new AnonymousDoubleValues(@in);
        }

        private sealed class AnonymousDoubleValues(DoubleValues @in) : DoubleValues
        {
            public override double DoubleValue()
            {
                return Math.Sqrt(@in.DoubleValue());
            }

            public override bool AdvanceExact(int doc)
            {
                return @in.AdvanceExact(doc);
            }

            public override int AdvanceShallow(int target)
            {
                return @in.AdvanceShallow(target);
            }

            public override float GetMaxScore(int upTo)
            {
                float innerMax = @in.GetMaxScore(upTo);
                return Float.IsInfinite(innerMax) ? float.PositiveInfinity : (float)Math.Sqrt(innerMax);
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        public override bool Equals(object o)
        {
            return o == this;
        }

        public override int GetHashCode()
        {
            return JavaSystem.IdentityHashCode(this);
        }

        public override string ToString()
        {
            return "customSqrt(val)";
        }
    }

    public virtual void TestMaxScoreNonMonotonicFunction()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "nonmonotonic", Field.Store.No));
                    doc.Add(new NumericDocValuesField("val", i * 10));
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query baseQuery = new TermQuery(new Term(TextFieldName, "nonmonotonic"));

                // A non-monotonic function (neither increasing nor decreasing)
                // specifying Monotonicity.NONE
                DoubleValuesSource valSource = DoubleValuesSource.FromField("val", (v) => Math.Sin((double)v), DoubleValuesSource.Monotonicity.None);
                Query scriptQuery = new FunctionScoreQuery(baseQuery, valSource);

                LeafReaderContext ctx = reader.Leaves()[0];
                Weight weight = scriptQuery.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                ScorerSupplier supplier = weight.ScorerSupplier(ctx);
                AssertNotNull(supplier);
                Scorer scorer = supplier.Get(long.MaxValue);

                int maxDoc = ctx.Reader().MaxDoc();
                scorer.AdvanceShallow(0);
                float maxScore = scorer.GetMaxScore(maxDoc);

                // Since the function is neither increasing nor decreasing (Monotonicity.NONE),
                // we cannot compute a tight block-level max score bound using the skipper.
                // Therefore, it must return Float.PositiveInfinity, meaning the doc block
                // cannot be pruned or skipped.
                AssertEquals(float.PositiveInfinity, maxScore, 0F);
            }
        }
    }

    public virtual void TestConstantLambdaMonotonicity()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            using (IndexWriter indexWriter = new IndexWriter(dir, conf))
            {
                for (int i = 1; i <= 100; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField(TextFieldName, "constant test", Field.Store.No));
                    doc.Add(new NumericDocValuesField("val", i * 10));
                    indexWriter.AddDocument(doc);
                }

                indexWriter.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query baseQuery = new TermQuery(new Term(TextFieldName, "constant"));

                // Create the three value sources with different monotonicity settings,
                // all using the same constant lambda function: f(v) = 5.0
                DoubleValuesSource sourceIncreasing = DoubleValuesSource.FromField("val", (_) => 5.0, DoubleValuesSource.Monotonicity.Increasing);
                DoubleValuesSource sourceDecreasing = DoubleValuesSource.FromField("val", (_) => 5.0, DoubleValuesSource.Monotonicity.Decreasing);
                DoubleValuesSource sourceNone = DoubleValuesSource.FromField("val", (_) => 5.0, DoubleValuesSource.Monotonicity.None);

                Query qIncreasing = new FunctionScoreQuery(baseQuery, sourceIncreasing);
                Query qDecreasing = new FunctionScoreQuery(baseQuery, sourceDecreasing);
                Query qNone = new FunctionScoreQuery(baseQuery, sourceNone);

                // 1. Verify that all three queries produce the exact same top docs and scores
                TopDocs tdIncreasing = searcher.Search(qIncreasing, 10);
                TopDocs tdDecreasing = searcher.Search(qDecreasing, 10);
                TopDocs tdNone = searcher.Search(qNone, 10);

                AssertEquals(tdIncreasing.totalHits.value, tdDecreasing.totalHits.value);
                AssertEquals(tdIncreasing.totalHits.value, tdNone.totalHits.value);
                AssertEquals(tdIncreasing.scoreDocs.Length, tdDecreasing.scoreDocs.Length);
                AssertEquals(tdIncreasing.scoreDocs.Length, tdNone.scoreDocs.Length);

                for (int i = 0; i < tdIncreasing.scoreDocs.Length; i++)
                {
                    AssertEquals(tdIncreasing.scoreDocs[i].doc, tdDecreasing.scoreDocs[i].doc);
                    AssertEquals(tdIncreasing.scoreDocs[i].doc, tdNone.scoreDocs[i].doc);
                    AssertEquals(tdIncreasing.scoreDocs[i].score, tdDecreasing.scoreDocs[i].score, 1e-5F);
                    AssertEquals(tdIncreasing.scoreDocs[i].score, tdNone.scoreDocs[i].score, 1e-5F);
                }

                // 2. Verify that they calculate appropriate maxScore bounds
                LeafReaderContext ctx = reader.Leaves()[0];

                // INCREASING
                Weight wInc = qIncreasing.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                Scorer scorerInc = wInc.ScorerSupplier(ctx).Get(long.MaxValue);
                scorerInc.AdvanceShallow(0);
                float maxScoreInc = scorerInc.GetMaxScore(ctx.Reader().MaxDoc());

                // DECREASING
                Weight wDec = qDecreasing.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                Scorer scorerDec = wDec.ScorerSupplier(ctx).Get(long.MaxValue);
                scorerDec.AdvanceShallow(0);
                float maxScoreDec = scorerDec.GetMaxScore(ctx.Reader().MaxDoc());

                // NONE
                Weight wNone = qNone.CreateWeight(searcher, ScoreMode.TopScores, 1F);
                Scorer scorerNone = wNone.ScorerSupplier(ctx).Get(long.MaxValue);
                scorerNone.AdvanceShallow(0);
                float maxScoreNone = scorerNone.GetMaxScore(ctx.Reader().MaxDoc());

                if (ctx.Reader().GetDocValuesSkipper("val") != null)
                {
                    // If skipper exists, INCREASING and DECREASING should compute a tight finite max score
                    // (5.0 * innerMaxScore)
                    AssertFalse(Float.IsInfinite(maxScoreInc));
                    AssertFalse(Float.IsInfinite(maxScoreDec));
                    AssertEquals(maxScoreInc, maxScoreDec, 1e-5F);
                }

                // NONE must always return Float.PositiveInfinity
                AssertEquals(float.PositiveInfinity, maxScoreNone, 0F);
            }
        }
    }

    private sealed class LogScorePlusFourValuesSource : DoubleValuesSource
    {
        internal static readonly LogScorePlusFourValuesSource Instance = new LogScorePlusFourValuesSource();

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new LogScorePlusFourValues(scores);
        }

        public override bool NeedsScores()
        {
            return true;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher reader)
        {
            return this;
        }

        public override int GetHashCode()
        {
            return typeof(LogScorePlusFourValuesSource).GetHashCode();
        }

        public override bool Equals(object obj)
        {
            return obj is LogScorePlusFourValuesSource;
        }

        public override string ToString()
        {
            return "ln(score + 4)";
        }

        private sealed class LogScorePlusFourValues(DoubleValues scores) : DoubleValues
        {
            public override double DoubleValue()
            {
                return Math.Log(scores.DoubleValue() + 4);
            }

            public override bool AdvanceExact(int doc)
            {
                return scores.AdvanceExact(doc);
            }
        }
    }
}
