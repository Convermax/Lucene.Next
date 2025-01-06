using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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
public class TestBooleanMinShouldMatch : LuceneTestCase
{
    private static Lucene.Store.Directory index;
    private static IndexReader r;
    private static IndexSearcher s;
    [BeforeClass]
    public static void BeforeClass()
    {
        string[] data = new string[]
        {
            "A 1 2 3 4 5 6",
            "Z       4 5 6",
            null,
            "B   2   4 5 6",
            "Y     3   5 6",
            null,
            "C     3     6",
            "X       4 5 6"
        };
        index = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), index);
        for (int i = 0; i < data.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", String.ValueOf(i), Field.Store.YES)); // Field.Keyword("id",String.valueOf(i)));
            // Field.Keyword("all","all"));
            doc.Add(NewStringField("all", "all", Field.Store.YES));
            if (null != data[i])
            {
                // Field.Text("data",data[i]));
                doc.Add(NewTextField("data", data[i], Field.Store.YES));
            }

            w.AddDocument(doc);
        }

        r = w.GetReader();
        s = NewSearcher(r);
        w.Dispose(); // System.out.println("Set up " + getName());
    }

    [AfterClass]
    public static void AfterClass()
    {
        s = null;
        r.Dispose();
        r = null;
        index.Dispose();
        index = null;
    }

    public virtual void VerifyNrHits(Query q, int expected)
    {
        // bs1
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        if (expected != h.Length)
        {
            PrintHits(GetTestName(), h, s);
        }

        AssertEquals("result count", expected, h.Length);
        // System.out.println("TEST: now check");
        // bs2
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(1000, int.MaxValue);
        ScoreDoc[] h2 = s.Search(q, collectorManager).scoreDocs;
        if (expected != h2.Length)
        {
            PrintHits(GetTestName(), h2, s);
        }

        AssertEquals("result count (bs2)", expected, h2.Length);
        QueryUtils.Check(Random(), q, s);
    }

    public virtual void TestAllOptional()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        for (int i = 1; i <= 4; i++)
        {
            // false, false);
            q.Add(new TermQuery(new Term("data", "" + i)), BooleanClause.Occur.SHOULD);
        }

        // match at least two of 4
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 2);
    }

    public virtual void TestOneReqAndSomeOptional()
    {
        /* one required, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.SHOULD);
        // 2 of 3 optional
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 5);
    }

    public virtual void TestSomeReqAndSomeOptional()
    {
        /* two required, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.SHOULD);
        // 2 of 3 optional
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 5);
    }

    public virtual void TestOneProhibAndSomeOptional()
    {
        /* one prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // 2 of 3 optional
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestSomeProhibAndSomeOptional()
    {
        /* two prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "C")), BooleanClause.Occur.MUST_NOT);
        // 2 of 3 optional
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestOneReqOneProhibAndSomeOptional()
    {
        /* one required, one prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // 3 of 4 optional
        q.SetMinimumNumberShouldMatch(3);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestSomeReqOneProhibAndSomeOptional()
    {
        /* two required, one prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // 3 of 4 optional
        q.SetMinimumNumberShouldMatch(3);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestOneReqSomeProhibAndSomeOptional()
    {
        /* one required, two prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "C")), BooleanClause.Occur.MUST_NOT);
        // 3 of 4 optional
        q.SetMinimumNumberShouldMatch(3);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestSomeReqSomeProhibAndSomeOptional()
    {
        /* two required, two prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "C")), BooleanClause.Occur.MUST_NOT);
        // 3 of 4 optional
        q.SetMinimumNumberShouldMatch(3);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestMinHigherThenNumOptional()
    {
        /* two required, two prohibited, some optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "5")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "4")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST_NOT);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // false, false);
        q.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        // false, true );
        q.Add(new TermQuery(new Term("data", "C")), BooleanClause.Occur.MUST_NOT);
        // 90 of 4 optional ?!?!?!
        q.SetMinimumNumberShouldMatch(90);
        VerifyNrHits(q.Build(), 0);
    }

    public virtual void TestMinEqualToNumOptional()
    {
        /* two required, two optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // false, false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.SHOULD);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "6")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.SHOULD);
        // 2 of 2 optional
        q.SetMinimumNumberShouldMatch(2);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestOneOptionalEqualToMin()
    {
        /* two required, one optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // false, false);
        q.Add(new TermQuery(new Term("data", "3")), BooleanClause.Occur.SHOULD);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.MUST);
        // 1 of 1 optional
        q.SetMinimumNumberShouldMatch(1);
        VerifyNrHits(q.Build(), 1);
    }

    public virtual void TestNoOptionalButMin()
    {
        /* two required, no optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // true,  false);
        q.Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.MUST);
        // 1 of 0 optional
        q.SetMinimumNumberShouldMatch(1);
        VerifyNrHits(q.Build(), 0);
    }

    public virtual void TestNoOptionalButMin2()
    {
        /* one required, no optional */
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        // true,  false);
        q.Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.MUST);
        // 1 of 0 optional
        q.SetMinimumNumberShouldMatch(1);
        VerifyNrHits(q.Build(), 0);
    }

    public virtual void TestRandomQueries()
    {
        string field = "data";
        string[] vals = new[]
        {
            "1",
            "2",
            "3",
            "4",
            "5",
            "6",
            "A",
            "Z",
            "B",
            "Y",
            "Z",
            "X",
            "foo"
        };
        int maxLev = 4;
        // callback object to set a random setMinimumNumberShouldMatch
        TestBoolean2.Callback minNrCB = new AnonymousCallback(field, vals);
        // increase number of iterations for more complete testing
        int num = AtLeast(20);
        for (int i = 0; i < num; i++)
        {
            int lev = Random().NextInt(maxLev);
            long seed = Random().NextLong();
            BooleanQuery.Builder q1 = TestBoolean2.RandBoolQuery(new Random(seed), true, lev, field, vals, null);
            // BooleanQuery q2 = TestBoolean2.randBoolQuery(new Random(seed), lev, field, vals, minNrCB);
            BooleanQuery.Builder q2 = TestBoolean2.RandBoolQuery(new Random(seed), true, lev, field, vals, null);
            // only set minimumNumberShouldMatch on the top level query since setting
            // at a lower level can change the score.
            minNrCB.PostCreate(q2);
            // Can't use Hits because normalized scores will mess things
            // up.  The non-sorting version of search() that returns TopDocs
            // will not normalize scores.
            TopDocs top1 = s.Search(q1.Build(), 100);
            TopDocs top2 = s.Search(q2.Build(), 100);
            if (i < 100)
            {
                QueryUtils.Check(Random(), q1.Build(), s);
                QueryUtils.Check(Random(), q2.Build(), s);
            }

            AssertSubsetOfSameScores(q2.Build(), top1, top2);
        } // System.out.println("Total hits:"+tot);
    }

    private sealed class AnonymousCallback : TestBoolean2.Callback
    {
        public void PostCreate(BooleanQuery.Builder q)
        {
            int opt = 0;
            foreach (BooleanClause clause in q.Build().Clauses())
            {
                if (clause.Occur() == BooleanClause.Occur.SHOULD)
                    opt++;
            }

            q.SetMinimumNumberShouldMatch(Random().NextInt(opt + 2));
            if (Random().NextBoolean())
            {
                // also add a random negation
                Term randomTerm = new Term(field, vals[Random().NextInt(vals.length)]);
                q.Add(new TermQuery(randomTerm), BooleanClause.Occur.MUST_NOT);
            }
        }

        private readonly string field;
        private readonly string[] vals;
        public AnonymousCallback(string field, string[] vals)
        {
            this.field = field;
            this.vals = vals;
        }
    }

    private void AssertSubsetOfSameScores(BooleanQuery q, TopDocs top1, TopDocs top2)
    {
        // The constrained query
        // should be a subset to the unconstrained query.
        if (top2.totalHits.Value() > top1.totalHits.Value())
        {
            Fail("Constrained results not a subset:\n" + CheckHits.TopdocsString(top1, 0, 0) + CheckHits.TopdocsString(top2, 0, 0) + "for query:" + q.ToString());
        }

        int numScoringClauses = q.GetClauses(Occur.SHOULD).Count + q.GetClauses(Occur.MUST).Count;
        for (int hit = 0; hit < top2.totalHits.Value(); hit++)
        {
            int id = top2.scoreDocs[hit].doc;
            float score = top2.scoreDocs[hit].score;
            bool found = false;
            // find this doc in other hits
            for (int other = 0; other < top1.totalHits.Value(); other++)
            {
                if (top1.scoreDocs[other].doc == id)
                {
                    found = true;
                    float otherScore = top1.scoreDocs[other].score;
                    // check if scores match
                    AssertEquals("Doc " + id + " scores don't match\n" + CheckHits.TopdocsString(top1, 0, 0) + CheckHits.TopdocsString(top2, 0, 0) + "for query:" + q.ToString(), score, otherScore, Math.Ulp(score) * numScoringClauses);
                }
            }

            // check if subset
            if (!found)
                Fail("Doc " + id + " not found\n" + CheckHits.TopdocsString(top1, 0, 0) + CheckHits.TopdocsString(top2, 0, 0) + "for query:" + q.ToString());
        }
    }

    public virtual void TestRewriteMSM1()
    {
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        q2.SetMinimumNumberShouldMatch(1);
        TopDocs top1 = s.Search(q1.Build(), 100);
        TopDocs top2 = s.Search(q2.Build(), 100);
        AssertSubsetOfSameScores(q2.Build(), top1, top2);
    }

    public virtual void TestRewriteNegate()
    {
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD);
        q2.Add(new TermQuery(new Term("data", "Z")), BooleanClause.Occur.MUST_NOT);
        TopDocs top1 = s.Search(q1.Build(), 100);
        TopDocs top2 = s.Search(q2.Build(), 100);
        AssertSubsetOfSameScores(q2.Build(), top1, top2);
    }

    public virtual void TestFlattenInnerDisjunctions()
    {
        Query q = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.MUST).Build();
        VerifyNrHits(q, 1);
        Query inner = new BooleanQuery.Builder().Add(new TermQuery(new Term("all", "all")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("data", "1")), BooleanClause.Occur.SHOULD).Build();
        q = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(inner, BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("data", "2")), BooleanClause.Occur.MUST).Build();
        VerifyNrHits(q, 0);
    }

    protected virtual void PrintHits(string test, ScoreDoc[] h, IndexSearcher searcher)
    {
        DummySystem.err.Println("------- " + test + " -------");
        DecimalFormat f = new DecimalFormat("0.000000", DecimalFormatSymbols.GetInstance(Locale.ROOT));
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < h.Length; i++)
        {
            Lucene.Document.Document d = storedFields.Document(h[i].doc);
            float score = h[i].score;
            DummySystem.err.Println("#" + i + ": " + f.Format(score) + " - " + d["id"] + " - " + d["data"]);
        }
    }
}