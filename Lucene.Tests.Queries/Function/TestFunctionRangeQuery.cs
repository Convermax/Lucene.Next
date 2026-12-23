using Lucene.Index;
using Lucene.Search;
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
public class TestFunctionRangeQuery : FunctionTestSetup
{
    internal IndexReader indexReader;
    internal IndexSearcher indexSearcher;
    [BeforeClass]
    public static void BeforeClass()
    {
        // doMultiSegment
        CreateIndex(true);
    }

    public TestFunctionRangeQuery()
    {
        Before();
    }

    protected virtual void Before()
    {
        indexReader = DirectoryReader.Open(dir);
        indexSearcher = NewSearcher(indexReader);
    }
    public override void Dispose()
    {
        indexReader.Dispose();
        base.Dispose();
    }

    public virtual void TestRangeInt()
    {
        DoTestRange(INT_VALUESOURCE);
    }

    public virtual void TestRangeIntMultiValued()
    {
        DoTestRange(INT_MV_MAX_VALUESOURCE);
        DoTestRange(INT_MV_MIN_VALUESOURCE);
    }

    public virtual void TestRangeFloat()
    {
        DoTestRange(FLOAT_VALUESOURCE);
    }

    public virtual void TestRangeFloatMultiValued()
    {
        DoTestRange(FLOAT_MV_MAX_VALUESOURCE);
        DoTestRange(FLOAT_MV_MIN_VALUESOURCE);
    }

    private void DoTestRange(ValueSource valueSource)
    {
        Query rangeQuery = new FunctionRangeQuery(valueSource, 2, 4, true, false);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, N_DOCS).scoreDocs;
        ExpectScores(scoreDocs, 3, 2);
        rangeQuery = new FunctionRangeQuery(valueSource, 2, 4, false, true);
        scoreDocs = indexSearcher.Search(rangeQuery, N_DOCS).scoreDocs;
        ExpectScores(scoreDocs, 4, 3);
    }

    public virtual void TestDeleted()
    {
        DoTestDeleted(INT_VALUESOURCE);
    }

    public virtual void TestDeletedMultiValued()
    {
        DoTestDeleted(INT_MV_MAX_VALUESOURCE);
        DoTestDeleted(INT_MV_MIN_VALUESOURCE);
    }

    private void DoTestDeleted(ValueSource valueSource)
    {
        // We delete doc with #3. Note we don't commit it to disk; we search using a near real-time
        // reader.
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        try
        {
            writer.DeleteDocuments(new FunctionRangeQuery(valueSource, 3, 3, true, true)); // delete the one with #3
            if (Asserts.Enabled && !(writer.HasDeletions()))
                throw new InvalidOperationException("writer.HasDeletions()");
            using (IndexReader indexReader2 = DirectoryReader.Open(writer))
            {
                IndexSearcher indexSearcher2 = new IndexSearcher(indexReader2);
                TopDocs topDocs = indexSearcher2.Search(new FunctionRangeQuery(valueSource, 3, 4, true, true), N_DOCS);
                // missing #3 because it's deleted
                ExpectScores(topDocs.scoreDocs, 4);
            }
        }
        finally
        {
            writer.Rollback();
            writer.Dispose();
        }
    }

    public virtual void TestExplain()
    {
        Query rangeQuery = new FunctionRangeQuery(INT_VALUESOURCE, 2, 2, true, true);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, N_DOCS).scoreDocs;
        Explanation explain = indexSearcher.Explain(rangeQuery, scoreDocs[0].doc);
        // Just validate it looks reasonable
        AssertEquals("2.0 = frange(int(" + INT_FIELD + ")):[2 TO 2]\n" + "  2.0 = int(" + INT_FIELD + ")=2\n", explain.ToString());
    }

    public virtual void TestExplainMultiValued()
    {
        Query rangeQuery = new FunctionRangeQuery(INT_MV_MIN_VALUESOURCE, 2, 2, true, true);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, N_DOCS).scoreDocs;
        Explanation explain = indexSearcher.Explain(rangeQuery, scoreDocs[0].doc);
        // Just validate it looks reasonable
        AssertEquals("2.0 = frange(int(" + INT_FIELD_MV_MIN + ",MIN)):[2 TO 2]\n" + "  2.0 = int(" + INT_FIELD_MV_MIN + ",MIN)=2\n", explain.ToString());
    }

    public virtual void TestTwoRangeQueries()
    {
        Query rq1 = new FunctionRangeQuery(INT_VALUESOURCE, 2, 4, true, true);
        Query rq2 = new FunctionRangeQuery(INT_VALUESOURCE, 8, 10, true, true);
        Query bq = new BooleanQuery.Builder().Add(rq1, BooleanClause.Occur.SHOULD).Add(rq2, BooleanClause.Occur.SHOULD).Build();
        ScoreDoc[] scoreDocs = indexSearcher.Search(bq, N_DOCS).scoreDocs;
        ExpectScores(scoreDocs, 10, 9, 8, 4, 3, 2);
    }

    private void ExpectScores(ScoreDoc[] scoreDocs, params int[] docScores)
    {
        AssertEquals(docScores.Length, scoreDocs.Length);
        for (int i = 0; i < docScores.Length; i++)
        {
            AssertEquals(docScores[i], scoreDocs[i].score, 0.0);
        }
    }
}