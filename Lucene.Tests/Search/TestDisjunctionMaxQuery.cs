using System.Text;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Search;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestDisjunctionMaxQuery : LuceneTestCase
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float ScoreCompThresh = 0.0000F;
    /// <summary>
    /// Similarity to eliminate tf, idf and lengthNorm effects to isolate test case.
    ///
    /// <p>same as TestRankingSimilarity in TestRanking.zip from
    /// http://issues.apache.org/jira/browse/LUCENE-323
    /// </summary>
    private class TestSimilarity : ClassicSimilarity
    {
        public TestSimilarity()
        {
        }

        public override float Tf(float freq)
        {
            if (freq > 0.0F)
                return 1.0F;
            else
                return 0.0F;
        }

        public override float LengthNorm(int length)
        {
            // Disable length norm
            return 1;
        }

        public override float Idf(long docFreq, long docCount)
        {
            return 1.0F;
        }
    }

    public Similarity sim = new TestSimilarity();
    public Directory index;
    public IndexReader r;
    public IndexSearcher s;
    private static readonly FieldType nonAnalyzedType = new FieldType(TextField.TypeStored);
    static TestDisjunctionMaxQuery()
    {
        nonAnalyzedType.IsTokenized = false;
    }

    public override void SetUp()
    {
        base.SetUp();
        index = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Similarity = sim;
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), index, iwc);
        // hed is the most important field, dek is secondary
        // d1 is an "ok" match for: albino elephant
        {
            Document d1 = new Document();
            // Field.Keyword("id",
            d1.Add(NewField("id", "d1", nonAnalyzedType));
            // "d1"));
            // Field.Text("hed", "elephant"));
            d1.Add(NewTextField("hed", "elephant", Field.Store.Yes));
            // Field.Text("dek", "elephant"));
            d1.Add(NewTextField("dek", "elephant", Field.Store.Yes));
            writer.AddDocument(d1);
        }

        // d2 is a "good" match for: albino elephant
        {
            Document d2 = new Document();
            // Field.Keyword("id",
            d2.Add(NewField("id", "d2", nonAnalyzedType));
            // "d2"));
            // Field.Text("hed", "elephant"));
            d2.Add(NewTextField("hed", "elephant", Field.Store.Yes));
            // Field.Text("dek",
            d2.Add(NewTextField("dek", "albino", Field.Store.Yes));
            // "albino"));
            // Field.Text("dek", "elephant"));
            d2.Add(NewTextField("dek", "elephant", Field.Store.Yes));
            writer.AddDocument(d2);
        }

        // d3 is a "better" match for: albino elephant
        {
            Document d3 = new Document();
            // Field.Keyword("id",
            d3.Add(NewField("id", "d3", nonAnalyzedType));
            // "d3"));
            // Field.Text("hed",
            d3.Add(NewTextField("hed", "albino", Field.Store.Yes));
            // "albino"));
            // Field.Text("hed", "elephant"));
            d3.Add(NewTextField("hed", "elephant", Field.Store.Yes));
            writer.AddDocument(d3);
        }

        // d4 is the "best" match for: albino elephant
        {
            Document d4 = new Document();
            // Field.Keyword("id",
            d4.Add(NewField("id", "d4", nonAnalyzedType));
            // "d4"));
            // Field.Text("hed",
            d4.Add(NewTextField("hed", "albino", Field.Store.Yes));
            // "albino"));
            // Field.Text("hed", "elephant"));
            d4.Add(NewField("hed", "elephant", nonAnalyzedType));
            // Field.Text("dek",
            d4.Add(NewTextField("dek", "albino", Field.Store.Yes));
            // "albino"));
            writer.AddDocument(d4);
        }

        writer.ForceMerge(1);
        r = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        s = new IndexSearcher(r);
        s.Similarity = sim;
    }

    public override void Dispose()
    {
        r.Dispose();
        index.Dispose();
        base.Dispose();
    }

    public virtual void TestSkipToFirsttimeMiss()
    {
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(Arrays.AsList(Tq("id", "d1"), Tq("dek", "DOES_NOT_EXIST")), 0.0F);
        QueryUtils.Check(Random(), dq, s);
        AssertTrue(s.TopReaderContext is LeafReaderContext);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.Complete, 1);
        LeafReaderContext context = (LeafReaderContext)s.TopReaderContext;
        Scorer ds = dw.GetScorer(context);
        bool skipOk = ds.GetIterator().Advance(3) != DocIdSetIterator.NoMoreDocs;
        if (skipOk)
        {
            Fail("firsttime skipTo found a match? ... " + r.GetStoredFields().GetDocument(ds.DocID)["id"]);
        }
    }

    public virtual void TestSkipToFirsttimeHit()
    {
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(Arrays.AsList(Tq("dek", "albino"), Tq("dek", "DOES_NOT_EXIST")), 0.0F);
        AssertTrue(s.TopReaderContext is LeafReaderContext);
        QueryUtils.Check(Random(), dq, s);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.Complete, 1);
        LeafReaderContext context = (LeafReaderContext)s.TopReaderContext;
        Scorer ds = dw.GetScorer(context);
        AssertTrue("firsttime skipTo found no match", ds.GetIterator().Advance(3) != DocIdSetIterator.NoMoreDocs);
        AssertEquals("found wrong docid", "d4", r.GetStoredFields().GetDocument(ds.DocID)["id"]);
    }

    public virtual void TestSimpleEqualScores1()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "albino"), Tq("hed", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].Score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].Score, ScoreCompThresh);
            }
        }
        catch (Exception)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw;
        }
    }

    public virtual void TestSimpleEqualScores2()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(Tq("dek", "albino"), Tq("dek", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            float score = h[0].Score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].Score, ScoreCompThresh);
            }
        }
        catch (Exception)
        {
            PrintHits("testSimpleEqualScores2", h, s);
            throw;
        }
    }

    public virtual void TestSimpleEqualScores3()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "albino"), Tq("hed", "elephant"), Tq("dek", "albino"), Tq("dek", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].Score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].Score, ScoreCompThresh);
            }
        }
        catch (Exception)
        {
            PrintHits("testSimpleEqualScores3", h, s);
            throw;
        }
    }

    public virtual void TestSimpleTiebreaker()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(Tq("dek", "albino"), Tq("dek", "elephant")), 0.01F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            AssertEquals("wrong first", "d2", s.GetStoredFields().GetDocument(h[0].Doc)["id"]);
            float score0 = h[0].Score;
            float score1 = h[1].Score;
            float score2 = h[2].Score;
            AssertTrue("d2 does not have better score then others: " + score0 + " >? " + score1, score0 > score1);
            AssertEquals("d4 and d1 don't have equal scores", score1, score2, ScoreCompThresh);
        }
        catch (Exception)
        {
            PrintHits("testSimpleTiebreaker", h, s);
            throw;
        }
    }

    public virtual void TestBooleanRequiredEqualScores()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.0F);
            // true,false);
            q.Add(q1, Occur.Must);
            QueryUtils.Check(Random(), q1, s);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.0F);
            // true,false);
            q.Add(q2, Occur.Must);
            QueryUtils.Check(Random(), q2, s);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).ScoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            float score = h[0].Score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].Score, ScoreCompThresh);
            }
        }
        catch (Exception)
        {
            PrintHits("testBooleanRequiredEqualScores1", h, s);
            throw;
        }
    }

    public virtual void TestBooleanOptionalNoTiebreaker()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.0F);
            // false,false);
            q.Add(q1, Occur.Should);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.0F);
            // false,false);
            q.Add(q2, Occur.Should);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).ScoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].Score;
            for (int i = 1; i < h.Length - 1; i++)
            {
                /* note: -1 */
                AssertEquals("score #" + i + " is not the same", score, h[i].Score, ScoreCompThresh);
            }

            AssertEquals("wrong last", "d1", s.GetStoredFields().GetDocument(h[h.Length - 1].Doc)["id"]);
            float score1 = h[h.Length - 1].Score;
            AssertTrue("d1 does not have worse score then others: " + score + " >? " + score1, score > score1);
        }
        catch (Exception)
        {
            PrintHits("testBooleanOptionalNoTiebreaker", h, s);
            throw;
        }
    }

    public virtual void TestBooleanOptionalWithTiebreaker()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.01F);
            // false,false);
            q.Add(q1, Occur.Should);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(Arrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.01F);
            // false,false);
            q.Add(q2, Occur.Should);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).ScoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score0 = h[0].Score;
            float score1 = h[1].Score;
            float score2 = h[2].Score;
            float score3 = h[3].Score;
            string doc0 = s.GetStoredFields().GetDocument(h[0].Doc)["id"];
            string doc1 = s.GetStoredFields().GetDocument(h[1].Doc)["id"];
            string doc2 = s.GetStoredFields().GetDocument(h[2].Doc)["id"];
            string doc3 = s.GetStoredFields().GetDocument(h[3].Doc)["id"];
            AssertTrue("doc0 should be d2 or d4: " + doc0, doc0.Equals("d2") || doc0.Equals("d4"));
            AssertTrue("doc1 should be d2 or d4: " + doc0, doc1.Equals("d2") || doc1.Equals("d4"));
            AssertEquals("score0 and score1 should match", score0, score1, ScoreCompThresh);
            AssertEquals("wrong third", "d3", doc2);
            AssertTrue("d3 does not have worse score then d2 and d4: " + score1 + " >? " + score2, score1 > score2);
            AssertEquals("wrong fourth", "d1", doc3);
            AssertTrue("d1 does not have worse score then d3: " + score2 + " >? " + score3, score2 > score3);
        }
        catch (Exception)
        {
            PrintHits("testBooleanOptionalWithTiebreaker", h, s);
            throw;
        }
    }

    public virtual void TestBooleanOptionalWithTiebreakerAndBoost()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(Arrays.AsList<Query>(Tq("hed", "albino", 1.5F), Tq("dek", "albino")), 0.01F);
            // false,false);
            q.Add(q1, Occur.Should);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(Arrays.AsList<Query>(Tq("hed", "elephant", 1.5F), Tq("dek", "elephant")), 0.01F);
            // false,false);
            q.Add(q2, Occur.Should);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).ScoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score0 = h[0].Score;
            float score1 = h[1].Score;
            float score2 = h[2].Score;
            float score3 = h[3].Score;
            string doc0 = s.GetStoredFields().GetDocument(h[0].Doc)["id"];
            string doc1 = s.GetStoredFields().GetDocument(h[1].Doc)["id"];
            string doc2 = s.GetStoredFields().GetDocument(h[2].Doc)["id"];
            string doc3 = s.GetStoredFields().GetDocument(h[3].Doc)["id"];
            AssertEquals("doc0 should be d4: ", "d4", doc0);
            AssertEquals("doc1 should be d3: ", "d3", doc1);
            AssertEquals("doc2 should be d2: ", "d2", doc2);
            AssertEquals("doc3 should be d1: ", "d1", doc3);
            AssertTrue("d4 does not have a better score then d3: " + score0 + " >? " + score1, score0 > score1);
            AssertTrue("d3 does not have a better score then d2: " + score1 + " >? " + score2, score1 > score2);
            AssertTrue("d3 does not have a better score then d1: " + score2 + " >? " + score3, score2 > score3);
        }
        catch (Exception)
        {
            PrintHits("testBooleanOptionalWithTiebreakerAndBoost", h, s);
            throw;
        }
    }

    public virtual void TestRewriteBoolean()
    {
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 1.0F);
        Query rewritten = s.Rewrite(q);
        Query expected = new BooleanQuery.Builder().Add(sub1, Occur.Should).Add(sub2, Occur.Should).Build();
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteEmpty()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Collections.EmptyList<Query>(), 0.0F);
        Query rewritten = s.Rewrite(q);
        Query expected = MatchNoDocsQuery.Instance;
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteAllMatchNoDocs()
    {
        // All disjuncts rewrite to MatchNoDocsQuery -> should return MatchNoDocsQuery
        Query sub1 = new MatchNoDocsQuery("test1");
        Query sub2 = new MatchNoDocsQuery("test2");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.0F);
        Query rewritten = s.Rewrite(q);
        AssertEquals(MatchNoDocsQuery.Instance, rewritten);
    }

    public virtual void TestRewriteSingleSurvivor()
    {
        // One disjunct rewrites to MatchNoDocsQuery, other matches -> should return the matching one
        Query sub = Tq("hed", "albino");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(sub, new MatchNoDocsQuery("test")), 0.0F);
        Query rewritten = s.Rewrite(q);
        AssertEquals(sub, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocs()
    {
        // Mixed: some MatchNoDocsQuery, some real queries -> should filter out MatchNoDocsQuery
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2, new MatchNoDocsQuery("test")), 0.0F);
        Query rewritten = s.Rewrite(q);
        DisjunctionMaxQuery expected = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.0F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocsWithTieBreaker()
    {
        // Verify tie breaker multiplier is preserved when filtering MatchNoDocsQuery
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2, new MatchNoDocsQuery("test")), 0.1F);
        Query rewritten = s.Rewrite(q);
        DisjunctionMaxQuery expected = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.1F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestDisjunctOrderAndEquals()
    {
        // the order that disjuncts are provided in should not matter for equals() comparisons
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        Query q1 = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 1.0F);
        Query q2 = new DisjunctionMaxQuery(Arrays.AsList(sub2, sub1), 1.0F);
        AssertEquals(q1, q2);
    }

    /* Inspired from TestIntervals.testIntervalDisjunctionToStringStability */
    public virtual void TestCasesWhenDisjunctOrderMatters()
    {
        int clauseNbr = Random().NextInt(22) + 4; // ensure a reasonably large minimum number of clauses
        string[] terms = new string[clauseNbr];
        for (int i = 0; i < clauseNbr; i++)
        {
            terms[i] = ((char)('a' + i)).ToString();
        }

        string expected = Arrays.Stream(terms).Map((term) => "test:" + term).Collect(Collectors.Joining(" | ", "(", ")~1.0"));
        DisjunctionMaxQuery source = new DisjunctionMaxQuery(terms.Select(term => Tq("test", term)).ToList(), 1.0F);
        AssertEquals(expected, source.ToString(""));
        ICollection<Query> disjuncts = source.Disjuncts;
        AssertEquals(terms.Length, disjuncts.Count);
        int idx = 0;
        foreach (Query query in disjuncts)
        {
            AssertEquals(terms[idx], ((TermQuery)query).Term.Text);
            idx++;
        }
    }

    public virtual void TestRandomTopDocs()
    {
        DoTestRandomTopDocs(2, 0.05F, 0.05F);
        DoTestRandomTopDocs(2, 1.0F, 0.05F);
        DoTestRandomTopDocs(3, 1.0F, 0.5F, 0.05F);
        DoTestRandomTopDocs(4, 1.0F, 0.5F, 0.05F, 0F);
        DoTestRandomTopDocs(4, 1.0F, 0.5F, 0.05F, 0F);
    }

    public virtual void TestExplainMatch()
    {
        // Both match
        Query sub1 = Tq("hed", "elephant");
        Query sub2 = Tq("dek", "elephant");
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.Complete, 1);
        LeafReaderContext context = (LeafReaderContext)s.TopReaderContext;
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("max of:", explanation.Description);
        // Two matching sub queries should be included in the explanation details
        AssertEquals(2, explanation.Details.Length);
    }

    public virtual void TestExplainNoMatch()
    {
        // No match
        Query sub1 = Tq("abc", "elephant");
        Query sub2 = Tq("def", "elephant");
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.Complete, 1);
        LeafReaderContext context = (LeafReaderContext)s.TopReaderContext;
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("No matching clause", explanation.Description);
        // Two non-matching sub queries should be included in the explanation details
        AssertEquals(2, explanation.Details.Length);
    }

    public virtual void TestExplainMatch_OneNonMatchingSubQuery_NotIncludedInExplanation()
    {
        // Matches
        Query sub1 = Tq("hed", "elephant");
        // Doesn't match
        Query sub2 = Tq("def", "elephant");
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(Arrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.Complete, 1);
        LeafReaderContext context = (LeafReaderContext)s.TopReaderContext;
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("max of:", explanation.Description);
        // Only the matching sub query (sub1) should be included in the explanation details
        AssertEquals(1, explanation.Details.Length);
    }

    private void DoTestRandomTopDocs(int numFields, params double[] freqs)
    {
        if (Asserts.Enabled && !(numFields == freqs.Length))
            throw new InvalidOperationException("numFields==freqs.length");
        Directory dir = NewDirectory();
        IndexWriterConfig config = new IndexWriterConfig(new StandardAnalyzer());
        IndexWriter w = new IndexWriter(dir, config);
        int numDocs = TestNightly ? AtLeast(1000) : AtLeast(100); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            for (int j = 0; j < numFields; j++)
            {
                StringBuilder builder = new StringBuilder();
                int numAs = Random().NextDouble() < freqs[j] ? 0 : 1 + Random().NextInt(5);
                for (int k = 0; k < numAs; k++)
                {
                    if (builder.Length > 0)
                    {
                        builder.Append(' ');
                    }

                    builder.Append('a');
                }

                if (Random().NextBoolean())
                {
                    doc.Add(new StringField("field", "c", Field.Store.No));
                }

                int numOthers = Random().NextBoolean() ? 0 : 1 + Random().NextInt(5);
                for (int k = 0; k < numOthers; k++)
                {
                    if (builder.Length > 0)
                    {
                        builder.Append(' ');
                    }

                    builder.Append(Convert.ToString(Random().NextInt()));
                }

                doc.Add(new TextField(Convert.ToString(j), new StringReader(builder.ToString())));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        for (int i = 0; i < 4; i++)
        {
            IList<Query> clauses = new List<Query>();
            for (int j = 0; j < numFields; j++)
            {
                if (i % 2 == 1)
                {
                    clauses.Add(Tq(Convert.ToString(j), "a"));
                }
                else
                {
                    float boost = Random().NextBoolean() ? 0 : Random().NextFloat();
                    if (boost > 0)
                    {
                        clauses.Add(Tq(Convert.ToString(j), "a", boost));
                    }
                    else
                    {
                        clauses.Add(Tq(Convert.ToString(j), "a"));
                    }
                }
            }

            float tieBreaker = Random().NextFloat();
            Query query = new DisjunctionMaxQuery(clauses, tieBreaker);
            CheckHits.CheckTopScores(Random(), query, searcher);
            query = new BooleanQuery.Builder().Add(new DisjunctionMaxQuery(clauses, tieBreaker), Occur.Must).Add(Tq("field", "c"), Occur.Filter).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Ensure generics and type inference play nicely together
    public virtual void TestGenerics()
    {
        var query = new DisjunctionMaxQuery(new string[] { "term" }.Select(term => Tq("test", term)).ToList(), 1.0F);
        AssertEquals(1, query.Disjuncts.Count);
        var disjuncts = ListUtils.Of<Query>(new RegexpQuery(new Term("field", "foobar")), new WildcardQuery(new Term("field", "foobar")));
        query = new DisjunctionMaxQuery(disjuncts, 1.0F);
        AssertEquals(2, query.Disjuncts.Count);
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual TermQuery Tq(string f, string t)
    {
        return new TermQuery(new Term(f, t));
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual BoostQuery Tq(string f, string t, float b)
    {
        Query q = Tq(f, t);
        return new BoostQuery(q, b);
    }

    protected virtual void PrintHits(string test, ScoreDoc[] h, IndexSearcher searcher)
    {
        JavaSystem.Err.Println("------- " + test + " -------");
        DecimalFormat f = new DecimalFormat("0.000000000", DecimalFormatSymbols.GetInstance(Locale.Root));
        StoredFields storedFields = searcher.GetStoredFields();
        for (int i = 0; i < h.Length; i++)
        {
            Document d = storedFields.GetDocument(h[i].Doc);
            float score = h[i].Score;
            JavaSystem.Err.Println("#" + i + ": " + f.Format(score) + " - " + d["id"]);
        }
    }
}
