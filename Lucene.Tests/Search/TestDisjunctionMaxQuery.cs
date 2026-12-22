using Lucene.Analysis.Standard;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestDisjunctionMaxQuery : LuceneTestCase
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float SCORE_COMP_THRESH = 0.0000F;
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
    public Lucene.Store.Directory index;
    public IndexReader r;
    public IndexSearcher s;
    private static readonly FieldType nonAnalyzedType = new FieldType(TextField.TYPE_STORED);
    static TestDisjunctionMaxQuery()
    {
        nonAnalyzedType.SetTokenized(false);
    }

    public override void SetUp()
    {
        base.SetUp();
        index = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), index, NewIndexWriterConfig(new MockAnalyzer(Random())).SetSimilarity(sim).SetMergePolicy(NewLogMergePolicy()));
        // hed is the most important field, dek is secondary
        // d1 is an "ok" match for: albino elephant
        {
            Lucene.Document.Document d1 = new Lucene.Document.Document();
            // Field.Keyword("id",
            d1.Add(NewField("id", "d1", nonAnalyzedType));
            // "d1"));
            // Field.Text("hed", "elephant"));
            d1.Add(NewTextField("hed", "elephant", Field.Store.YES));
            // Field.Text("dek", "elephant"));
            d1.Add(NewTextField("dek", "elephant", Field.Store.YES));
            writer.AddDocument(d1);
        }

        // d2 is a "good" match for: albino elephant
        {
            Lucene.Document.Document d2 = new Lucene.Document.Document();
            // Field.Keyword("id",
            d2.Add(NewField("id", "d2", nonAnalyzedType));
            // "d2"));
            // Field.Text("hed", "elephant"));
            d2.Add(NewTextField("hed", "elephant", Field.Store.YES));
            // Field.Text("dek",
            d2.Add(NewTextField("dek", "albino", Field.Store.YES));
            // "albino"));
            // Field.Text("dek", "elephant"));
            d2.Add(NewTextField("dek", "elephant", Field.Store.YES));
            writer.AddDocument(d2);
        }

        // d3 is a "better" match for: albino elephant
        {
            Lucene.Document.Document d3 = new Lucene.Document.Document();
            // Field.Keyword("id",
            d3.Add(NewField("id", "d3", nonAnalyzedType));
            // "d3"));
            // Field.Text("hed",
            d3.Add(NewTextField("hed", "albino", Field.Store.YES));
            // "albino"));
            // Field.Text("hed", "elephant"));
            d3.Add(NewTextField("hed", "elephant", Field.Store.YES));
            writer.AddDocument(d3);
        }

        // d4 is the "best" match for: albino elephant
        {
            Lucene.Document.Document d4 = new Lucene.Document.Document();
            // Field.Keyword("id",
            d4.Add(NewField("id", "d4", nonAnalyzedType));
            // "d4"));
            // Field.Text("hed",
            d4.Add(NewTextField("hed", "albino", Field.Store.YES));
            // "albino"));
            // Field.Text("hed", "elephant"));
            d4.Add(NewField("hed", "elephant", nonAnalyzedType));
            // Field.Text("dek",
            d4.Add(NewTextField("dek", "albino", Field.Store.YES));
            // "albino"));
            writer.AddDocument(d4);
        }

        writer.ForceMerge(1);
        r = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        s = new IndexSearcher(r);
        s.SetSimilarity(sim);
    }

    public override void Dispose()
    {
        r.Dispose();
        index.Dispose();
        base.Dispose();
    }

    public virtual void TestSkipToFirsttimeMiss()
    {
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("id", "d1"), Tq("dek", "DOES_NOT_EXIST")), 0.0F);
        QueryUtils.Check(Random(), dq, s);
        AssertTrue(s.GetTopReaderContext() is LeafReaderContext);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = (LeafReaderContext)(s.GetTopReaderContext());
        Scorer ds = dw.Scorer(context);
        bool skipOk = ds.GetEnumerator().Advance(3) != DocIdSetIterator.NO_MORE_DOCS;
        if (skipOk)
        {
            Fail("firsttime skipTo found a match? ... " + r.StoredFields().Document(ds.DocID())["id"]);
        }
    }

    public virtual void TestSkipToFirsttimeHit()
    {
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("dek", "albino"), Tq("dek", "DOES_NOT_EXIST")), 0.0F);
        AssertTrue(s.GetTopReaderContext() is LeafReaderContext);
        QueryUtils.Check(Random(), dq, s);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = (LeafReaderContext)(s.GetTopReaderContext());
        Scorer ds = dw.Scorer(context);
        AssertTrue("firsttime skipTo found no match", ds.GetEnumerator().Advance(3) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals("found wrong docid", "d4", r.StoredFields().Document(ds.DocID())["id"]);
    }

    public virtual void TestSimpleEqualScores1()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino"), Tq("hed", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].score, SCORE_COMP_THRESH);
            }
        }
        catch (Exception e)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw e;
        }
    }

    public virtual void TestSimpleEqualScores2()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("dek", "albino"), Tq("dek", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            float score = h[0].score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].score, SCORE_COMP_THRESH);
            }
        }
        catch (Exception e)
        {
            PrintHits("testSimpleEqualScores2", h, s);
            throw e;
        }
    }

    public virtual void TestSimpleEqualScores3()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino"), Tq("hed", "elephant"), Tq("dek", "albino"), Tq("dek", "elephant")), 0.0F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].score, SCORE_COMP_THRESH);
            }
        }
        catch (Exception e)
        {
            PrintHits("testSimpleEqualScores3", h, s);
            throw e;
        }
    }

    public virtual void TestSimpleTiebreaker()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("dek", "albino"), Tq("dek", "elephant")), 0.01F);
        QueryUtils.Check(Random(), q, s);
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            AssertEquals("wrong first", "d2", s.StoredFields().Document(h[0].doc)["id"]);
            float score0 = h[0].score;
            float score1 = h[1].score;
            float score2 = h[2].score;
            AssertTrue("d2 does not have better score then others: " + score0 + " >? " + score1, score0 > score1);
            AssertEquals("d4 and d1 don't have equal scores", score1, score2, SCORE_COMP_THRESH);
        }
        catch (Exception e)
        {
            PrintHits("testSimpleTiebreaker", h, s);
            throw e;
        }
    }

    public virtual void TestBooleanRequiredEqualScores()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.0F);
            // true,false);
            q.Add(q1, BooleanClause.Occur.MUST);
            QueryUtils.Check(Random(), q1, s);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.0F);
            // true,false);
            q.Add(q2, BooleanClause.Occur.MUST);
            QueryUtils.Check(Random(), q2, s);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).scoreDocs;
        try
        {
            AssertEquals("3 docs should match " + q.ToString(), 3, h.Length);
            float score = h[0].score;
            for (int i = 1; i < h.Length; i++)
            {
                AssertEquals("score #" + i + " is not the same", score, h[i].score, SCORE_COMP_THRESH);
            }
        }
        catch (Exception e)
        {
            PrintHits("testBooleanRequiredEqualScores1", h, s);
            throw e;
        }
    }

    public virtual void TestBooleanOptionalNoTiebreaker()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.0F);
            // false,false);
            q.Add(q1, BooleanClause.Occur.SHOULD);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.0F);
            // false,false);
            q.Add(q2, BooleanClause.Occur.SHOULD);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).scoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score = h[0].score;
            for (int i = 1; i < h.Length - 1; i++)
            {
                /* note: -1 */
                AssertEquals("score #" + i + " is not the same", score, h[i].score, SCORE_COMP_THRESH);
            }

            AssertEquals("wrong last", "d1", s.StoredFields().Document(h[h.Length - 1].doc)["id"]);
            float score1 = h[h.Length - 1].score;
            AssertTrue("d1 does not have worse score then others: " + score + " >? " + score1, score > score1);
        }
        catch (Exception e)
        {
            PrintHits("testBooleanOptionalNoTiebreaker", h, s);
            throw e;
        }
    }

    public virtual void TestBooleanOptionalWithTiebreaker()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino"), Tq("dek", "albino")), 0.01F);
            // false,false);
            q.Add(q1, BooleanClause.Occur.SHOULD);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "elephant"), Tq("dek", "elephant")), 0.01F);
            // false,false);
            q.Add(q2, BooleanClause.Occur.SHOULD);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).scoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score0 = h[0].score;
            float score1 = h[1].score;
            float score2 = h[2].score;
            float score3 = h[3].score;
            string doc0 = s.StoredFields().Document(h[0].doc)["id"];
            string doc1 = s.StoredFields().Document(h[1].doc)["id"];
            string doc2 = s.StoredFields().Document(h[2].doc)["id"];
            string doc3 = s.StoredFields().Document(h[3].doc)["id"];
            AssertTrue("doc0 should be d2 or d4: " + doc0, doc0.Equals("d2") || doc0.Equals("d4"));
            AssertTrue("doc1 should be d2 or d4: " + doc0, doc1.Equals("d2") || doc1.Equals("d4"));
            AssertEquals("score0 and score1 should match", score0, score1, SCORE_COMP_THRESH);
            AssertEquals("wrong third", "d3", doc2);
            AssertTrue("d3 does not have worse score then d2 and d4: " + score1 + " >? " + score2, score1 > score2);
            AssertEquals("wrong fourth", "d1", doc3);
            AssertTrue("d1 does not have worse score then d3: " + score2 + " >? " + score3, score2 > score3);
        }
        catch (Exception e)
        {
            PrintHits("testBooleanOptionalWithTiebreaker", h, s);
            throw e;
        }
    }

    public virtual void TestBooleanOptionalWithTiebreakerAndBoost()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        {
            DisjunctionMaxQuery q1 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "albino", 1.5F), Tq("dek", "albino")), 0.01F);
            // false,false);
            q.Add(q1, BooleanClause.Occur.SHOULD);
        }

        {
            DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(DummyArrays.AsList(Tq("hed", "elephant", 1.5F), Tq("dek", "elephant")), 0.01F);
            // false,false);
            q.Add(q2, BooleanClause.Occur.SHOULD);
        }

        QueryUtils.Check(Random(), q.Build(), s);
        ScoreDoc[] h = s.Search(q.Build(), 1000).scoreDocs;
        try
        {
            AssertEquals("4 docs should match " + q.ToString(), 4, h.Length);
            float score0 = h[0].score;
            float score1 = h[1].score;
            float score2 = h[2].score;
            float score3 = h[3].score;
            string doc0 = s.StoredFields().Document(h[0].doc)["id"];
            string doc1 = s.StoredFields().Document(h[1].doc)["id"];
            string doc2 = s.StoredFields().Document(h[2].doc)["id"];
            string doc3 = s.StoredFields().Document(h[3].doc)["id"];
            AssertEquals("doc0 should be d4: ", "d4", doc0);
            AssertEquals("doc1 should be d3: ", "d3", doc1);
            AssertEquals("doc2 should be d2: ", "d2", doc2);
            AssertEquals("doc3 should be d1: ", "d1", doc3);
            AssertTrue("d4 does not have a better score then d3: " + score0 + " >? " + score1, score0 > score1);
            AssertTrue("d3 does not have a better score then d2: " + score1 + " >? " + score2, score1 > score2);
            AssertTrue("d3 does not have a better score then d1: " + score2 + " >? " + score3, score2 > score3);
        }
        catch (Exception e)
        {
            PrintHits("testBooleanOptionalWithTiebreakerAndBoost", h, s);
            throw e;
        }
    }

    public virtual void TestRewriteBoolean()
    {
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 1.0F);
        Query rewritten = s.Rewrite(q);
        Query expected = new BooleanQuery.Builder().Add(sub1, BooleanClause.Occur.SHOULD).Add(sub2, BooleanClause.Occur.SHOULD).Build();
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteEmpty()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Collections.EmptyList<Query>(), 0.0F);
        Query rewritten = s.Rewrite(q);
        Query expected = MatchNoDocsQuery.INSTANCE;
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteAllMatchNoDocs()
    {
        // All disjuncts rewrite to MatchNoDocsQuery -> should return MatchNoDocsQuery
        Query sub1 = new MatchNoDocsQuery("test1");
        Query sub2 = new MatchNoDocsQuery("test2");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.0F);
        Query rewritten = s.Rewrite(q);
        AssertEquals(MatchNoDocsQuery.INSTANCE, rewritten);
    }

    public virtual void TestRewriteSingleSurvivor()
    {
        // One disjunct rewrites to MatchNoDocsQuery, other matches -> should return the matching one
        Query sub = Tq("hed", "albino");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(sub, new MatchNoDocsQuery("test")), 0.0F);
        Query rewritten = s.Rewrite(q);
        AssertEquals(sub, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocs()
    {
        // Mixed: some MatchNoDocsQuery, some real queries -> should filter out MatchNoDocsQuery
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2, new MatchNoDocsQuery("test")), 0.0F);
        Query rewritten = s.Rewrite(q);
        DisjunctionMaxQuery expected = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.0F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestRewriteFilterMatchNoDocsWithTieBreaker()
    {
        // Verify tie breaker multiplier is preserved when filtering MatchNoDocsQuery
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2, new MatchNoDocsQuery("test")), 0.1F);
        Query rewritten = s.Rewrite(q);
        DisjunctionMaxQuery expected = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.1F);
        AssertEquals(expected, rewritten);
    }

    public virtual void TestDisjunctOrderAndEquals()
    {
        // the order that disjuncts are provided in should not matter for equals() comparisons
        Query sub1 = Tq("hed", "albino");
        Query sub2 = Tq("hed", "elephant");
        Query q1 = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 1.0F);
        Query q2 = new DisjunctionMaxQuery(DummyArrays.AsList(sub2, sub1), 1.0F);
        AssertEquals(q1, q2);
    }

    /* Inspired from TestIntervals.testIntervalDisjunctionToStringStability */
    public virtual void TestCasesWhenDisjunctOrderMatters()
    {
        int clauseNbr = Random().NextInt(22) + 4; // ensure a reasonably large minimum number of clauses
        string[] terms = new string[clauseNbr];
        for (int i = 0; i < clauseNbr; i++)
        {
            terms[i] = Character.ToString((char)(('a' + i)));
        }

        string expected = DummyArrays.Stream(terms).Map(((term) => "test:" + term)).Collect(Collectors.Joining(" | ", "(", ")~1.0"));
        DisjunctionMaxQuery source = new DisjunctionMaxQuery(Arrays.Stream(terms).Map(((term) => Tq("test", term))).ToList(), 1.0F);
        AssertEquals(expected, source.ToString(""));
        Collection<Query> disjuncts = source.GetDisjuncts();
        AssertEquals(terms.Length, disjuncts.Count);
        int i = 0;
        foreach (Query query in disjuncts)
        {
            AssertEquals(terms[i], ((TermQuery)(query)).GetTerm().Text());
            i++;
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
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = (LeafReaderContext)(s.GetTopReaderContext());
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("max of:", explanation.GetDescription());
        // Two matching sub queries should be included in the explanation details
        AssertEquals(2, explanation.GetDetails().Length);
    }

    public virtual void TestExplainNoMatch()
    {
        // No match
        Query sub1 = Tq("abc", "elephant");
        Query sub2 = Tq("def", "elephant");
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = (LeafReaderContext)(s.GetTopReaderContext());
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("No matching clause", explanation.GetDescription());
        // Two non-matching sub queries should be included in the explanation details
        AssertEquals(2, explanation.GetDetails().Length);
    }

    public virtual void TestExplainMatch_OneNonMatchingSubQuery_NotIncludedInExplanation()
    {
        // Matches
        Query sub1 = Tq("hed", "elephant");
        // Doesn't match
        Query sub2 = Tq("def", "elephant");
        DisjunctionMaxQuery dq = new DisjunctionMaxQuery(DummyArrays.AsList(sub1, sub2), 0.0F);
        Weight dw = s.CreateWeight(s.Rewrite(dq), ScoreMode.COMPLETE, 1);
        LeafReaderContext context = (LeafReaderContext)(s.GetTopReaderContext());
        Explanation explanation = dw.Explain(context, 1);
        AssertEquals("max of:", explanation.GetDescription());
        // Only the matching sub query (sub1) should be included in the explanation details
        AssertEquals(1, explanation.GetDetails().Length);
    }

    private void DoTestRandomTopDocs(int numFields, params double[] freqs)
    {
        if (!(numFields == freqs.Length))
            throw new InvalidOperationException("numFields==freqs.length");
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig(new StandardAnalyzer());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        int numDocs = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(100); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
                    doc.Add(new StringField("field", "c", Field.Store.NO));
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

                doc.Add(new TextField(Convert.ToString(j), new System.IO.StringReader(builder.ToString())));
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
            query = new BooleanQuery.Builder().Add(new DisjunctionMaxQuery(clauses, tieBreaker), BooleanClause.Occur.MUST).Add(Tq("field", "c"), BooleanClause.Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Ensure generics and type inference play nicely together
    public virtual void TestGenerics()
    {
        var query = new DisjunctionMaxQuery(Arrays.Stream(new string[] { "term" }).Map(((term) => Tq("test", term))).ToList(), 1.0F);
        AssertEquals(1, query.GetDisjuncts().Count);
        var disjuncts = List.Of(new RegexpQuery(new Term("field", "foobar")), new WildcardQuery(new Term("field", "foobar")));
        query = new DisjunctionMaxQuery(disjuncts, 1.0F);
        AssertEquals(2, query.GetDisjuncts().Count);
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
        DummySystem.err.Println("------- " + test + " -------");
        DecimalFormat f = new DecimalFormat("0.000000000", DecimalFormatSymbols.GetInstance(Locale.ROOT));
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < h.Length; i++)
        {
            Lucene.Document.Document d = storedFields.Document(h[i].doc);
            float score = h[i].score;
            DummySystem.err.Println("#" + i + ": " + f.Format(score) + " - " + d["id"]);
        }
    }
}