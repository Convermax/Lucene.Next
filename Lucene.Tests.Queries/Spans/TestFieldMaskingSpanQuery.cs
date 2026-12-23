using static Lucene.Queries.Spans.SpanTestUtil;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public class TestFieldMaskingSpanQuery : LuceneTestCase
{
    protected static Lucene.Document.Document Doc(Lucene.Document.Field[] fields)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        for (int i = 0; i < fields.Length; i++)
        {
            doc.Add(fields[i]);
        }

        return doc;
    }

    protected static Lucene.Document.Field Field(string name, string value)
    {
        return NewTextField(name, value, Lucene.Document.Field.Store.NO);
    }

    protected static IndexSearcher searcher;
    protected static Lucene.Store.Directory directory;
    protected static IndexReader reader;
    public TestFieldMaskingSpanQuery()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        writer.AddDocument(Doc(new Lucene.Document.Field[] { Field("id", "0"), Field("gender", "male"), Field("first", "james"), Field("last", "jones") }));
        writer.AddDocument(Doc(new Lucene.Document.Field[] { Field("id", "1"), Field("gender", "male"), Field("first", "james"), Field("last", "smith"), Field("gender", "female"), Field("first", "sally"), Field("last", "jones") }));
        writer.AddDocument(Doc(new Lucene.Document.Field[] { Field("id", "2"), Field("gender", "female"), Field("first", "greta"), Field("last", "jones"), Field("gender", "female"), Field("first", "sally"), Field("last", "smith"), Field("gender", "male"), Field("first", "james"), Field("last", "jones") }));
        writer.AddDocument(Doc(new Lucene.Document.Field[] { Field("id", "3"), Field("gender", "female"), Field("first", "lisa"), Field("last", "jones"), Field("gender", "male"), Field("first", "bob"), Field("last", "costas") }));
        writer.AddDocument(Doc(new Lucene.Document.Field[] { Field("id", "4"), Field("gender", "female"), Field("first", "sally"), Field("last", "smith"), Field("gender", "female"), Field("first", "linda"), Field("last", "dixit"), Field("gender", "male"), Field("first", "bubba"), Field("last", "jones") }));
        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = new IndexSearcher(GetOnlyLeafReader(reader));
    }

    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    protected virtual void Check(SpanQuery q, int[] docs)
    {
        CheckHits.CheckHitCollector(Random(), q, null, searcher, docs);
    }

    public virtual void TestRewrite0()
    {
        SpanQuery q = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "sally")), "first");
        SpanQuery qr = (SpanQuery)(searcher.Rewrite(q));
        QueryUtils.CheckEqual(q, qr);
        HashSet<Term> terms = new HashSet<Term>();
        qr.Visit(QueryVisitor.TermCollector(terms));
        AssertEquals(1, terms.Count);
    }

    public virtual void TestRewrite1()
    {
        // mask an anon SpanQuery class that rewrites to something else.
        SpanQuery q = new FieldMaskingSpanQuery(new AnonymousSpanTermQuery(new Term("last", "sally")), "first");
        SpanQuery qr = (SpanQuery)(searcher.Rewrite(q));
        QueryUtils.CheckUnequal(q, qr);
        HashSet<Term> terms = new HashSet<Term>();
        qr.Visit(QueryVisitor.TermCollector(terms));
        AssertEquals(2, terms.Count);
    }

    private sealed class AnonymousSpanTermQuery : SpanTermQuery
    {
        public AnonymousSpanTermQuery(Term term) : base(term)
        {
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            return new SpanOrQuery(new SpanTermQuery(new Term("first", "sally")), new SpanTermQuery(new Term("first", "james")));
        }
    }

    public virtual void TestRewrite2()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("last", "smith"));
        SpanQuery q2 = new SpanTermQuery(new Term("last", "jones"));
        SpanQuery q = new SpanNearQuery(new SpanQuery[] { q1, new FieldMaskingSpanQuery(q2, "last") }, 1, true);
        Query qr = searcher.Rewrite(q);
        QueryUtils.CheckEqual(q, qr);
        HashSet<Term> set = new HashSet<Term>();
        qr.Visit(QueryVisitor.TermCollector(set));
        AssertEquals(2, set.Count);
    }

    public virtual void TestEquality1()
    {
        SpanQuery q1 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "sally")), "first");
        SpanQuery q2 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "sally")), "first");
        SpanQuery q3 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "sally")), "XXXXX");
        SpanQuery q4 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "XXXXX")), "first");
        SpanQuery q5 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("xXXX", "sally")), "first");
        QueryUtils.CheckEqual(q1, q2);
        QueryUtils.CheckUnequal(q1, q3);
        QueryUtils.CheckUnequal(q1, q4);
        QueryUtils.CheckUnequal(q1, q5);
    }

    public virtual void TestNoop0()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("last", "sally"));
        SpanQuery q = new FieldMaskingSpanQuery(q1, "first");
        Check(q, new int[] { });
    }

    public virtual void TestNoop1()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("last", "smith"));
        SpanQuery q2 = new SpanTermQuery(new Term("last", "jones"));
        SpanQuery q = new SpanNearQuery(new SpanQuery[] { q1, new FieldMaskingSpanQuery(q2, "last") }, 0, true);
        Check(q, new int[] { 1, 2 });
        q = new SpanNearQuery(new SpanQuery[] { new FieldMaskingSpanQuery(q1, "last"), new FieldMaskingSpanQuery(q2, "last") }, 0, true);
        Check(q, new int[] { 1, 2 });
    }

    public virtual void TestSimple1()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("first", "james"));
        SpanQuery q2 = new SpanTermQuery(new Term("last", "jones"));
        SpanQuery q = new SpanNearQuery(new SpanQuery[] { q1, new FieldMaskingSpanQuery(q2, "first") }, -1, false);
        Check(q, new int[] { 0, 2 });
        q = new SpanNearQuery(new SpanQuery[] { new FieldMaskingSpanQuery(q2, "first"), q1 }, -1, false);
        Check(q, new int[] { 0, 2 });
        q = new SpanNearQuery(new SpanQuery[] { q2, new FieldMaskingSpanQuery(q1, "last") }, -1, false);
        Check(q, new int[] { 0, 2 });
        q = new SpanNearQuery(new SpanQuery[] { new FieldMaskingSpanQuery(q1, "last"), q2 }, -1, false);
        Check(q, new int[] { 0, 2 });
    }

    public virtual void TestMaskingFieldNotIndexed()
    {
        AssertNull(searcher.FieldStats("missing"));
        SpanQuery q1 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("first", "james")), "missing");
        SpanQuery q2 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("last", "jones")), "missing");
        // SpanNearQuery only matches in segments that index its field
        Check(new SpanNearQuery(new SpanQuery[] { q1, q2 }, -1, false), new int[0]);
        SpanQuery q3 = new FieldMaskingSpanQuery(new SpanTermQuery(new Term("first", "bob")), "missing");
        SpanQuery or = new SpanOrQuery(q1, q3);
        Check(or, new int[] { 0, 1, 2, 3 });
        TopDocs topDocs = searcher.Search(or, 10);
        AssertEquals(4, topDocs.totalHits.value);
        foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
        {
            AssertTrue(scoreDoc.score > 0F);
        }
    }

    public virtual void TestMaskingFieldNotIndexedUsesTermFieldStats()
    {
        RecordingSimilarity similarity = new RecordingSimilarity();
        IndexSearcher s = new IndexSearcher(searcher.GetIndexReader());
        s.SetSimilarity(similarity);
        s.CreateWeight(s.Rewrite(MaskedJamesOrBob()), ScoreMode.COMPLETE, 1F);
        FieldStats first = s.FieldStats("first");
        AssertEquals(new FieldStats("missing", first.maxDoc, first.docCount, first.sumTotalTermFreq, first.sumDocFreq), similarity.fieldStats);
    }

    public virtual void TestMaskingFieldNotIndexedNoFieldStats()
    {
        RecordingSimilarity similarity = new RecordingSimilarity();
        IndexSearcher s = new AnonymousIndexSearcher(searcher.GetIndexReader());
        s.SetSimilarity(similarity);
        s.CreateWeight(s.Rewrite(MaskedJamesOrBob()), ScoreMode.COMPLETE, 1F);
        // james: docFreq=3, totalTermFreq=3; bob: docFreq=1, totalTermFreq=1
        AssertEquals(new FieldStats("missing", s.GetIndexReader().MaxDoc(), 3, 4, 4), similarity.fieldStats);
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public AnonymousIndexSearcher(IndexReader r) : base(r)
        {
        }

        public override FieldStats FieldStats(string field)
        {
            return null;
        }
    }

    private static SpanQuery MaskedJamesOrBob()
    {
        return new SpanOrQuery(new FieldMaskingSpanQuery(new SpanTermQuery(new Term("first", "james")), "missing"), new FieldMaskingSpanQuery(new SpanTermQuery(new Term("first", "bob")), "missing"));
    }

    private sealed class RecordingSimilarity : Similarity
    {
        private readonly Similarity @delegate = new BM25Similarity();
        internal FieldStats fieldStats;
        public override SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            this.fieldStats = fieldStats;
            return @delegate.Scorer(boost, fieldStats, termStats);
        }
    }

    public virtual void TestSimple2()
    {
        AssumeTrue("Broken scoring: LUCENE-3723", searcher.GetSimilarity() is TFIDFSimilarity);
        SpanQuery q1 = new SpanTermQuery(new Term("gender", "female"));
        SpanQuery q2 = new SpanTermQuery(new Term("last", "smith"));
        SpanQuery q = new SpanNearQuery(new SpanQuery[] { q1, new FieldMaskingSpanQuery(q2, "gender") }, -1, false);
        Check(q, new int[] { 2, 4 });
        q = new SpanNearQuery(new SpanQuery[] { new FieldMaskingSpanQuery(q1, "id"), new FieldMaskingSpanQuery(q2, "id") }, -1, false);
        Check(q, new int[] { 2, 4 });
    }

    public virtual void TestSpans0()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("gender", "female"));
        SpanQuery q2 = new SpanTermQuery(new Term("first", "james"));
        SpanQuery q = new SpanOrQuery(q1, new FieldMaskingSpanQuery(q2, "gender"));
        Check(q, new int[] { 0, 1, 2, 3, 4 });
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(span, 0, 0, 1);
        AssertNext(span, 1, 0, 1);
        AssertNext(span, 1, 1, 2);
        AssertNext(span, 2, 0, 1);
        AssertNext(span, 2, 1, 2);
        AssertNext(span, 2, 2, 3);
        AssertNext(span, 3, 0, 1);
        AssertNext(span, 4, 0, 1);
        AssertNext(span, 4, 1, 2);
        AssertFinished(span);
    }

    public virtual void TestSpans1()
    {
        SpanQuery q1 = new SpanTermQuery(new Term("first", "sally"));
        SpanQuery q2 = new SpanTermQuery(new Term("first", "james"));
        SpanQuery qA = new SpanOrQuery(q1, q2);
        SpanQuery qB = new FieldMaskingSpanQuery(qA, "id");
        Check(qA, new int[] { 0, 1, 2, 4 });
        Check(qB, new int[] { 0, 1, 2, 4 });
        Spans spanA = qA.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        Spans spanB = qB.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        while (spanA.NextDoc() != Spans.NO_MORE_DOCS)
        {
            AssertNotSame("spanB not still going", Spans.NO_MORE_DOCS, spanB.NextDoc());
            while (spanA.NextStartPosition() != Spans.NO_MORE_POSITIONS)
            {
                AssertEquals("spanB start position", spanA.StartPosition(), spanB.NextStartPosition());
                AssertEquals("spanB end position", spanA.EndPosition(), spanB.EndPosition());
            }

            AssertEquals("spanB start position", Spans.NO_MORE_POSITIONS, spanB.NextStartPosition());
        }

        AssertEquals("spanB end doc", Spans.NO_MORE_DOCS, spanB.NextDoc());
    }

    public virtual void TestSpans2()
    {
        AssumeTrue("Broken scoring: LUCENE-3723", searcher.GetSimilarity() is TFIDFSimilarity);
        SpanQuery qA1 = new SpanTermQuery(new Term("gender", "female"));
        SpanQuery qA2 = new SpanTermQuery(new Term("first", "james"));
        SpanQuery qA = new SpanOrQuery(qA1, new FieldMaskingSpanQuery(qA2, "gender"));
        SpanQuery qB = new SpanTermQuery(new Term("last", "jones"));
        SpanQuery q = new SpanNearQuery(new SpanQuery[] { new FieldMaskingSpanQuery(qA, "id"), new FieldMaskingSpanQuery(qB, "id") }, -1, false);
        Check(q, new int[] { 0, 1, 2, 3 });
        Spans span = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(span, 0, 0, 1);
        AssertNext(span, 1, 1, 2);
        AssertNext(span, 2, 0, 1);
        AssertNext(span, 2, 2, 3);
        AssertNext(span, 3, 0, 1);
        AssertFinished(span);
    }

    public virtual string S(int doc, int start, int end)
    {
        return "s(" + doc + "," + start + "," + end + ")";
    }
}