using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestSpanCollection : LuceneTestCase
{
    protected IndexSearcher searcher;
    protected Directory directory;
    protected IndexReader reader;
    public static readonly string FieldName = "field";
    public static readonly FieldType Offsets = new FieldType(TextField.TypeStored);
    static TestSpanCollection()
    {
        Offsets.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
    }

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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        for (int i = 0; i < docFields.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewField(FieldName, docFields[i], Offsets));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
    }

    private class TermCollector : ISpanCollector
    {
        internal readonly HashSet<Term> terms = new HashSet<Term>();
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

    public virtual void TestNestedNearQuery()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term(FieldName, "w1"));
        SpanTermQuery q2 = new SpanTermQuery(new Term(FieldName, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FieldName, "w3"));
        SpanTermQuery q4 = new SpanTermQuery(new Term(FieldName, "w4"));
        SpanOrQuery q5 = new SpanOrQuery(q4, q3);
        SpanNearQuery q6 = new SpanNearQuery(new SpanQuery[] { q2, q5 }, 1, true);
        SpanNearQuery q7 = new SpanNearQuery(new SpanQuery[] { q1, q6 }, 1, true);
        TermCollector collector = new TermCollector();
        Spans spans = q7.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.IndexReader.Leaves[0], SpanWeight.Postings.Positions);
        AssertEquals(0, spans.Advance(0));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w1"), new Term(FieldName, "w2"), new Term(FieldName, "w3"));
        AssertEquals(3, spans.Advance(3));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w1"), new Term(FieldName, "w2"), new Term(FieldName, "w4"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w1"), new Term(FieldName, "w2"), new Term(FieldName, "w3"));
    }

    public virtual void TestOrQuery()
    {
        SpanTermQuery q2 = new SpanTermQuery(new Term(FieldName, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FieldName, "w3"));
        SpanOrQuery orQuery = new SpanOrQuery(q2, q3);
        TermCollector collector = new TermCollector();
        Spans spans = orQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.IndexReader.Leaves[0], SpanWeight.Postings.Positions);
        AssertEquals(1, spans.Advance(1));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w3"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w3"));
        AssertEquals(3, spans.Advance(3));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w2"));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w3"));
    }

    public virtual void TestSpanNotQuery()
    {
        SpanTermQuery q1 = new SpanTermQuery(new Term(FieldName, "w1"));
        SpanTermQuery q2 = new SpanTermQuery(new Term(FieldName, "w2"));
        SpanTermQuery q3 = new SpanTermQuery(new Term(FieldName, "w3"));
        SpanNearQuery nq = new SpanNearQuery(new SpanQuery[] { q1, q2 }, 2, true);
        SpanNotQuery notq = new SpanNotQuery(nq, q3);
        TermCollector collector = new TermCollector();
        Spans spans = notq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.IndexReader.Leaves[0], SpanWeight.Postings.Positions);
        AssertEquals(2, spans.Advance(2));
        spans.NextStartPosition();
        CheckCollectedTerms(spans, collector, new Term(FieldName, "w1"), new Term(FieldName, "w2"));
    }
}
