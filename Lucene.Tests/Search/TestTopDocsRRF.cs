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
public class TestTopDocsRRF : LuceneTestCase
{
    public virtual void TestBasics()
    {
        TopDocs td1 = new TopDocs(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 10F), new ScoreDoc(10, 5F), new ScoreDoc(20, 3F) });
        TopDocs td2 = new TopDocs(new TotalHits(80, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(10, 10F), new ScoreDoc(20, 5F) });
        TopDocs rrfTd = TopDocs.Rrf(3, 20, new TopDocs[] { td1, td2 });
        AssertEquals(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), rrfTd.totalHits);
        ScoreDoc[] rrfScoreDocs = rrfTd.scoreDocs;
        AssertEquals(3, rrfScoreDocs.Length);
        AssertEquals(10, rrfScoreDocs[0].doc);
        AssertEquals(-1, rrfScoreDocs[0].shardIndex);
        AssertEquals((float)((1D / (20 + 2) + 1D / (20 + 1))), rrfScoreDocs[0].score, 0F);
        AssertEquals(20, rrfScoreDocs[1].doc);
        AssertEquals(-1, rrfScoreDocs[1].shardIndex);
        AssertEquals((float)((1D / (20 + 3) + 1D / (20 + 2))), rrfScoreDocs[1].score, 0F);
        AssertEquals(42, rrfScoreDocs[2].doc);
        AssertEquals(-1, rrfScoreDocs[2].shardIndex);
        AssertEquals((float)((1D / (20 + 1))), rrfScoreDocs[2].score, 0F);
    }

    public virtual void TestShardIndex()
    {
        TopDocs td1 = new TopDocs(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 10F, 0), new ScoreDoc(10, 5F, 1), new ScoreDoc(20, 3F, 0) });
        TopDocs td2 = new TopDocs(new TotalHits(80, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(10, 10F, 1), new ScoreDoc(20, 5F, 1) });
        TopDocs rrfTd = TopDocs.Rrf(3, 20, new TopDocs[] { td1, td2 });
        AssertEquals(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), rrfTd.totalHits);
        ScoreDoc[] rrfScoreDocs = rrfTd.scoreDocs;
        AssertEquals(3, rrfScoreDocs.Length);
        AssertEquals(10, rrfScoreDocs[0].doc);
        AssertEquals(1, rrfScoreDocs[0].shardIndex);
        AssertEquals((float)((1D / (20 + 2) + 1D / (20 + 1))), rrfScoreDocs[0].score, 0F);
        AssertEquals(42, rrfScoreDocs[1].doc);
        AssertEquals(0, rrfScoreDocs[1].shardIndex);
        AssertEquals((float)((1D / (20 + 1))), rrfScoreDocs[1].score, 0F);
        AssertEquals(20, rrfScoreDocs[2].doc);
        AssertEquals(1, rrfScoreDocs[2].shardIndex);
        AssertEquals((float)((1D / (20 + 2))), rrfScoreDocs[2].score, 0F);
    }

    public virtual void TestInconsistentShardIndex()
    {
        TopDocs td1 = new TopDocs(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(42, 10F, 0), new ScoreDoc(10, 5F, 1), new ScoreDoc(20, 3F, 0) });
        TopDocs td2 = new TopDocs(new TotalHits(80, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[] { new ScoreDoc(10, 10F, -1), new ScoreDoc(20, 5F, -1) });
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TopDocs.Rrf(3, 20, new TopDocs[] { td1, td2 })));
        AssertTrue(e.GetMessage().Contains("shardIndex"));
    }

    public virtual void TestInvalidTopN()
    {
        TopDocs td1 = new TopDocs(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[0]);
        TopDocs td2 = new TopDocs(new TotalHits(80, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[0]);
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TopDocs.Rrf(0, 20, new TopDocs[] { td1, td2 })));
        AssertTrue(e.GetMessage().Contains("topN"));
    }

    public virtual void TestInvalidK()
    {
        TopDocs td1 = new TopDocs(new TotalHits(100, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[0]);
        TopDocs td2 = new TopDocs(new TotalHits(80, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO), new ScoreDoc[0]);
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TopDocs.Rrf(3, 0, new TopDocs[] { td1, td2 })));
        AssertTrue(e.GetMessage().Contains("k"));
    }
}