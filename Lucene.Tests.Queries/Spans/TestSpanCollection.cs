using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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
public class TestSpanCollection : LuceneTestCase
{
    protected IndexSearcher searcher;
    protected Lucene.Store.Directory directory;
    protected IndexReader reader;
    public static readonly string FIELD = "field";
    public static FieldType OFFSETS = new FieldType(TextField.TYPE_STORED);
    static TestSpanCollection()
    {
        OFFSETS.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < docFields.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewField(FIELD, docFields[i], OFFSETS));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
    }

    private class TermCollector : SpanCollector
    {
        internal readonly HashSet<Term> terms = new HashSet();
        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            terms.Add(term);
        }

        public virtual void Reset()
        {
            terms.Clear();
        }
    }

    protected string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3 zz",
        "w1 xx w2 yy w4",
        "w1 w2 w1 w4 w2 w3"
    };
    private void CheckCollectedTerms(Spans spans, TermCollector collector, params Term[] expectedTerms)
    {
        collector.Reset();
        spans.Collect(collector);
        foreach (Term t in expectedTerms)
        {
            AssertTrue("Missing term " + t, collector.terms.Contains(t));
        }

        AssertEquals("Unexpected terms found", expectedTerms.Length, collector.terms.Count);
    }

    [Test]
    public virtual void TestNestedNearQuery()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term(FIELD, "w1"));
        SpanTermQuery q2 = new SpanTermQuery(new Term(FIELD, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FIELD, "w3"));
        SpanTermQuery q4 = new SpanTermQuery(new Term(FIELD, "w4"));
        SpanOrQuery q5 = new SpanOrQuery(q4, q3);
        SpanNearQuery q6 = new SpanNearQuery(new SpanQuery[] { q2, q5 }, 1, true);
        SpanNearQuery q7 = new SpanNearQuery(new SpanQuery[] { q1, q6 }, 1, true);
        TermCollector collector = new TermCollector();
        Spans spans = q7.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(0, spans.Advance(0));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w1"), new Term(FIELD, "w2"), new Term(FIELD, "w3"));
        AssertEquals(3, spans.Advance(3));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w1"), new Term(FIELD, "w2"), new Term(FIELD, "w4"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w1"), new Term(FIELD, "w2"), new Term(FIELD, "w3"));
    }

    [Test]
    public virtual void TestOrQuery()
    {
        SpanTermQuery q2 = new SpanTermQuery(new Term(FIELD, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FIELD, "w3"));
        SpanOrQuery orQuery = new SpanOrQuery(q2, q3);
        TermCollector collector = new TermCollector();
        Spans spans = orQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(1, spans.Advance(1));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w3"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w3"));
        AssertEquals(3, spans.Advance(3));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w3"));
    }

    [Test]
    public virtual void TestSpanNotQuery()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term(FIELD, "w1"));
        SpanTermQuery q2 = new SpanTermQuery(new Term(FIELD, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FIELD, "w3"));
        SpanNearQuery nq = new SpanNearQuery(new SpanQuery[] { q1, q2 }, 2, true);
        SpanNotQuery notq = new SpanNotQuery(nq, q3);
        TermCollector collector = new TermCollector();
        Spans spans = notq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals(2, spans.Advance(2));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FIELD, "w1"), new Term(FIELD, "w2"));
    }
}