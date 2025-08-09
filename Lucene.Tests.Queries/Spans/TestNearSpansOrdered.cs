using static Lucene.Queries.Spans.SpanTestUtil;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public class TestNearSpansOrdered : LuceneTestCase
{
    protected IndexSearcher searcher;
    protected Lucene.Store.Directory directory;
    protected IndexReader reader;
    public static readonly string FIELD = "field";

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < docFields.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField(FIELD, docFields[i], Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
    }

    protected string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3 zz",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy w3 zz",
        "t1 t2 t2 t1",
        "g x x g g x x x g g x x g",
        "go to webpage"
    };
    protected virtual SpanNearQuery MakeQuery(string s1, string s2, string s3, int slop, bool inOrder)
    {
        return new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, s1)), new SpanTermQuery(new Term(FIELD, s2)), new SpanTermQuery(new Term(FIELD, s3)) }, slop, inOrder);
    }

    protected virtual SpanNearQuery MakeQuery()
    {
        return MakeQuery("w1", "w2", "w3", 1, true);
    }

    protected virtual SpanNearQuery MakeOverlappedQuery(string sqt1, string sqt2, bool sqOrdered, string t3, bool ordered)
    {
        return new SpanNearQuery(new SpanQuery[] { new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, sqt1)), new SpanTermQuery(new Term(FIELD, sqt2)) }, 1, sqOrdered), new SpanTermQuery(new Term(FIELD, t3)) }, 0, ordered);
    }

    public virtual void TestSpanNearQuery()
    {
        SpanNearQuery q = MakeQuery();
        CheckHits.DoCheckHits(Random(), q, FIELD, searcher, new int[] { 0, 1 });
    }

    public virtual string S(Spans span)
    {
        return S(span.DocID(), span.StartPosition(), span.EndPosition());
    }

    public virtual string S(int doc, int start, int end)
    {
        return "s(" + doc + "," + start + "," + end + ")";
    }

    public virtual void TestNearSpansNext()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(span, 0, 0, 3);
        AssertNext(span, 1, 0, 4);
        AssertFinished(span);
    }

    /// <summary>
    /// test does not imply that skipTo(doc+1) should work exactly the same as next -- it's only
    /// applicable in this case since we know doc does not contain more than one span
    /// </summary>
    public virtual void TestNearSpansAdvanceLikeNext()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(0, span.Advance(0));
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(0, 0, 3), S(span));
        AssertEquals(1, span.Advance(1));
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(1, 0, 4), S(span));
        AssertEquals(Spans.NO_MORE_DOCS, span.Advance(2));
    }

    public virtual void TestNearSpansNextThenAdvance()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNotSame(Spans.NO_MORE_DOCS, span.NextDoc());
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(0, 0, 3), S(span));
        AssertNotSame(Spans.NO_MORE_DOCS, span.Advance(1));
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(1, 0, 4), S(span));
        AssertEquals(Spans.NO_MORE_DOCS, span.NextDoc());
    }

    public virtual void TestNearSpansNextThenAdvancePast()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNotSame(Spans.NO_MORE_DOCS, span.NextDoc());
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(0, 0, 3), S(span));
        AssertEquals(Spans.NO_MORE_DOCS, span.Advance(2));
    }

    public virtual void TestNearSpansAdvancePast()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(Spans.NO_MORE_DOCS, span.Advance(2));
    }

    public virtual void TestNearSpansAdvanceTo0()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(0, span.Advance(0));
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(0, 0, 3), S(span));
    }

    public virtual void TestNearSpansAdvanceTo1()
    {
        SpanNearQuery q = MakeQuery();
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(1, span.Advance(1));
        AssertEquals(0, span.NextStartPosition());
        AssertEquals(S(1, 0, 4), S(span));
    }

    /// <summary>
    /// not a direct test of NearSpans, but a demonstration of how/when this causes problems
    /// </summary>
    public virtual void TestSpanNearScorerSkipTo1()
    {
        SpanNearQuery q = MakeQuery();
        Weight w = searcher.CreateWeight(searcher.Rewrite(q), ScoreMode.COMPLETE, 1);
        IndexReaderContext topReaderContext = searcher.GetTopReaderContext();
        LeafReaderContext leave = topReaderContext.Leaves()[0];
        Scorer s = w.Scorer(leave);
        AssertEquals(1, s.GetEnumerator().Advance(1));
    }

    public virtual void TestOverlappedOrderedSpan()
    {
        SpanNearQuery q = MakeOverlappedQuery("w5", "w3", false, "w4", true);
        CheckHits.DoCheckHits(Random(), q, FIELD, searcher, new int[] { });
    }

    public virtual void TestOverlappedNonOrderedSpan()
    {
        SpanNearQuery q = MakeOverlappedQuery("w3", "w5", true, "w4", false);
        CheckHits.DoCheckHits(Random(), q, FIELD, searcher, new int[] { 0 });
    }

    public virtual void TestNonOverlappedOrderedSpan()
    {
        SpanNearQuery q = MakeOverlappedQuery("w3", "w4", true, "w5", true);
        CheckHits.DoCheckHits(Random(), q, FIELD, searcher, new int[] { 0 });
    }

    public virtual void TestOrderedSpanIteration()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanOrQuery(new SpanTermQuery(new Term(FIELD, "w1")), new SpanTermQuery(new Term(FIELD, "w2"))), new SpanTermQuery(new Term(FIELD, "w4")) }, 10, true);
        Spans spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 0, 0, 4);
        AssertNext(spans, 0, 1, 4);
        AssertFinished(spans);
    }

    public virtual void TestOrderedSpanIterationSameTerms1()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, "t1")), new SpanTermQuery(new Term(FIELD, "t2")) }, 1, true);
        Spans spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 4, 0, 2);
        AssertFinished(spans);
    }

    public virtual void TestOrderedSpanIterationSameTerms2()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD, "t2")), new SpanTermQuery(new Term(FIELD, "t1")) }, 1, true);
        Spans spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 4, 1, 4);
        AssertNext(spans, 4, 2, 4);
        AssertFinished(spans);
    }

    /// <summary>
    /// not a direct test of NearSpans, but a demonstration of how/when this causes problems
    /// </summary>
    public virtual void TestSpanNearScorerExplain()
    {
        SpanNearQuery q = MakeQuery();
        Explanation e = searcher.Explain(q, 1);
        AssertTrue("Scorer explanation value for doc#1 isn't positive: " + e.ToString(), 0.0F <= e.GetValue().DoubleValue());
    }

    public virtual void TestGaps()
    {
        SpanNearQuery q = SpanNearQuery.NewOrderedNearQuery(FIELD).AddClause(new SpanTermQuery(new Term(FIELD, "w1"))).AddGap(1).AddClause(new SpanTermQuery(new Term(FIELD, "w2"))).Build();
        Spans spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 1, 0, 3);
        AssertNext(spans, 2, 0, 3);
        AssertFinished(spans);
        q = SpanNearQuery.NewOrderedNearQuery(FIELD).AddClause(new SpanTermQuery(new Term(FIELD, "w1"))).AddGap(1).AddClause(new SpanTermQuery(new Term(FIELD, "w2"))).AddGap(1).AddClause(new SpanTermQuery(new Term(FIELD, "w3"))).SetSlop(1).Build();
        spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 2, 0, 5);
        AssertNext(spans, 3, 0, 6);
        AssertFinished(spans);
    }

    public virtual void TestMultipleGaps()
    {
        SpanQuery q = SpanNearQuery.NewOrderedNearQuery(FIELD).AddClause(new SpanTermQuery(new Term(FIELD, "g"))).AddGap(2).AddClause(new SpanTermQuery(new Term(FIELD, "g"))).Build();
        Spans spans = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 5, 0, 4);
        AssertNext(spans, 5, 9, 13);
        AssertFinished(spans);
    }

    public virtual void TestNestedGaps()
    {
        SpanQuery q = SpanNearQuery.NewOrderedNearQuery(FIELD).AddClause(new SpanOrQuery(new SpanTermQuery(new Term(FIELD, "open")), SpanNearQuery.NewOrderedNearQuery(FIELD).AddClause(new SpanTermQuery(new Term(FIELD, "go"))).AddGap(1).Build())).AddClause(new SpanTermQuery(new Term(FIELD, "webpage"))).Build();
        TopDocs topDocs = searcher.Search(q, 1);
        AssertEquals(6, topDocs.scoreDocs[0].doc);
    } /*
    protected String[] docFields = {
    "w1 w2 w3 w4 w5",
    "w1 w3 w2 w3 zz",
    "w1 xx w2 yy w3",
    "w1 w3 xx w2 yy w3 zz",
    "t1 t2 t2 t1",
    "g x x g g x x x g g x x g",
    "go to webpage"
  };
   */
}