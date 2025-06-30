using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Function;
public class TestFieldScoreQuery : FunctionTestSetup
{
    [BeforeClass]
    public static void BeforeClass()
    {
        CreateIndex(true);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.INT returns docs in expected order.
    /// </summary>
    [Test]
    public virtual void TestRankInt()
    {
        DoTestRank(INT_VALUESOURCE);
    }

    [Test]
    public virtual void TestRankIntMultiValued()
    {
        DoTestRank(INT_MV_MAX_VALUESOURCE);
        DoTestRank(INT_MV_MIN_VALUESOURCE);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.FLOAT returns docs in expected order.
    /// </summary>
    [Test]
    public virtual void TestRankFloat()
    {
        // same values, but in flot format
        DoTestRank(FLOAT_VALUESOURCE);
    }

    [Test]
    public virtual void TestRankFloatMultiValued()
    {
        // same values, but in flot format
        DoTestRank(FLOAT_MV_MAX_VALUESOURCE);
        DoTestRank(FLOAT_MV_MIN_VALUESOURCE);
    }

    // Test that FieldScoreQuery returns docs in expected order.
    private void DoTestRank(ValueSource valueSource)
    {
        Query functionQuery = GetFunctionQuery(valueSource);
        IndexReader r = DirectoryReader.Open(dir);
        IndexSearcher s = NewSearcher(r);
        Log("test: " + functionQuery);
        QueryUtils.Check(Random(), functionQuery, s);
        ScoreDoc[] h = s.Search(functionQuery, 1000).scoreDocs;
        AssertEquals("All docs should be matched!", N_DOCS, h.Length);
        // greater than all ids of docs in this test
        string prevID = "ID" + (N_DOCS + 1);
        for (int i = 0; i < h.Length; i++)
        {
            string resID = s.StoredFields().Document(h[i].doc)[ID_FIELD];
            Log(i + ".   score=" + h[i].score + "  -  " + resID);
            Log(s.Explain(functionQuery, h[i].doc));
            AssertTrue("res id " + resID + " should be < prev res id " + prevID, resID.CompareTo(prevID) < 0);
            prevID = resID;
        }

        r.Dispose();
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.INT returns the expected scores.
    /// </summary>
    [Test]
    public virtual void TestExactScoreInt()
    {
        DoTestExactScore(INT_VALUESOURCE);
    }

    [Test]
    public virtual void TestExactScoreIntMultiValued()
    {
        DoTestExactScore(INT_MV_MAX_VALUESOURCE);
        DoTestExactScore(INT_MV_MIN_VALUESOURCE);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.FLOAT returns the expected scores.
    /// </summary>
    [Test]
    public virtual void TestExactScoreFloat()
    {
        // same values, but in flot format
        DoTestExactScore(FLOAT_VALUESOURCE);
    }

    [Test]
    public virtual void TestExactScoreFloatMultiValued()
    {
        // same values, but in flot format
        DoTestExactScore(FLOAT_MV_MAX_VALUESOURCE);
        DoTestExactScore(FLOAT_MV_MIN_VALUESOURCE);
    }

    // Test that FieldScoreQuery returns docs with expected score.
    private void DoTestExactScore(ValueSource valueSource)
    {
        Query functionQuery = GetFunctionQuery(valueSource);
        IndexReader r = DirectoryReader.Open(dir);
        IndexSearcher s = NewSearcher(r);
        TopDocs td = s.Search(functionQuery, 1000);
        AssertEquals("All docs should be matched!", N_DOCS, td.totalHits.Value());
        ScoreDoc[] sd = td.scoreDocs;
        foreach (ScoreDoc aSd in sd)
        {
            float score = aSd.score;
            Log(s.Explain(functionQuery, aSd.doc));
            string id = s.GetIndexReader().StoredFields().Document(aSd.doc)[ID_FIELD];
            // "ID7" --> 7.0
            float expectedScore = ExpectedFieldScore(id);
            AssertEquals("score of " + id + " shuould be " + expectedScore + " != " + score, expectedScore, score, TEST_SCORE_TOLERANCE_DELTA);
        }

        r.Dispose();
    }

    protected virtual Query GetFunctionQuery(ValueSource valueSource)
    {
        if (Random().NextBoolean())
        {
            return new FunctionQuery(valueSource);
        }
        else
        {
            // 1 is the lowest value
            int lower = (Random().NextBoolean() ? null : 1);
            // N_DOCS is the highest value
            int upper = (Random().NextBoolean() ? null : N_DOCS);
            return new FunctionRangeQuery(valueSource, lower, upper, true, true); // will match all docs based on the indexed data
        }
    }
}