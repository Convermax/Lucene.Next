using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Queries.Payloads;

public class TestPayloadSpans : LuceneTestCase
{
    private IndexSearcher searcher;
    private Similarity similarity = new ClassicSimilarity();
    protected IndexReader indexReader;
    private IndexReader closeIndexReader;
    private Directory directory;
    private PayloadHelper helper;
    public override void SetUp()
    {
        base.SetUp();
        helper = new PayloadHelper();
        searcher = helper.SetUp(Random(), similarity, 1000);
        indexReader = searcher.GetIndexReader();
    }

    public override void Dispose()
    {
        helper.TearDown();
        base.Dispose();
    }

    public virtual void TestSpanTermQuery()
    {
        SpanTermQuery stq;
        Lucene.Queries.Spans.Spans spans;
        stq = new SpanTermQuery(new Term(PayloadHelper.FieldName, "seventy"));
        spans = stq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 100, 1, 1, 1);
        stq = new SpanTermQuery(new Term(PayloadHelper.NoPayloadField, "seventy"));
        spans = stq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 100, 0, 0, 0);
    }

    public virtual void TestSpanFirst()
    {
        SpanQuery match;
        SpanFirstQuery sfq;
        match = new SpanTermQuery(new Term(PayloadHelper.FieldName, "one"));
        sfq = new SpanFirstQuery(match, 2);
        Lucene.Queries.Spans.Spans spans = sfq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        CheckSpans(spans, 109, 1, 1, 1);
        // Test more complicated subclause
        SpanQuery[] clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "hundred"));
        match = new SpanNearQuery(clauses, 0, true);
        sfq = new SpanFirstQuery(match, 2);
        CheckSpans(sfq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads), 100, 2, 1, 1);
        match = new SpanNearQuery(clauses, 0, false);
        sfq = new SpanFirstQuery(match, 2);
        CheckSpans(sfq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads), 100, 2, 1, 1);
    }

    public virtual void TestSpanNot()
    {
        SpanQuery[] clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "three"));
        SpanQuery spq = new SpanNearQuery(clauses, 5, true);
        SpanNotQuery snq = new SpanNotQuery(spq, new SpanTermQuery(new Term(PayloadHelper.FieldName, "two")));
        Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new PayloadAnalyzer()).SetSimilarity(similarity));
        Document doc = new Document();
        doc.Add(NewTextField(PayloadHelper.FieldName, "one two three one four three", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader reader = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        CheckSpans(snq.CreateWeight(NewSearcher(reader, false), ScoreMode.CompleteNoScores, 1F).GetSpans(reader.Leaves()[0], SpanWeight.Postings.Payloads), 1, new int[] { 2 });
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNestedSpans()
    {
        SpanTermQuery stq;
        Lucene.Queries.Spans.Spans spans;
        IndexSearcher searcher = GetSearcher();
        stq = new SpanTermQuery(new Term(PayloadHelper.FieldName, "mark"));
        spans = stq.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertNull(spans);
        SpanQuery[] clauses = new SpanQuery[3];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "rr"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "yy"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "xx"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 12, false);
        spans = spanNearQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 2, new int[] { 3, 3 });
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "xx"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "rr"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "yy"));
        spanNearQuery = new SpanNearQuery(clauses, 6, true);
        spans = spanNearQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 1, new int[] { 3 });
        clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "xx"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "rr"));
        spanNearQuery = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "yy"));
        clauses2[1] = spanNearQuery;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses2, 6, false);
        // yy within 6 of xx within 6 of rr
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 2, new int[] { 3, 3 });
        closeIndexReader.Dispose();
        directory.Dispose();
    }

    public virtual void TestFirstClauseWithoutPayload()
    {
        Lucene.Queries.Spans.Spans spans;
        IndexSearcher searcher = GetSearcher();
        SpanQuery[] clauses = new SpanQuery[3];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "nopayload"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "qq"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "ss"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "pp"));
        clauses2[1] = spanNearQuery;
        SpanNearQuery snq = new SpanNearQuery(clauses2, 6, false);
        SpanQuery[] clauses3 = new SpanQuery[2];
        clauses3[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "np"));
        clauses3[1] = snq;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses3, 6, false);
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 1, new int[] { 3 });
        closeIndexReader.Dispose();
        directory.Dispose();
    }

    public virtual void TestHeavilyNestedSpanQuery()
    {
        Lucene.Queries.Spans.Spans spans;
        IndexSearcher searcher = GetSearcher();
        SpanQuery[] clauses = new SpanQuery[3];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "two"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "three"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 5, true);
        clauses = new SpanQuery[3];
        clauses[0] = spanNearQuery;
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "five"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "six"));
        SpanNearQuery spanNearQuery2 = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "eleven"));
        clauses2[1] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "ten"));
        SpanNearQuery spanNearQuery3 = new SpanNearQuery(clauses2, 2, false);
        SpanQuery[] clauses3 = new SpanQuery[3];
        clauses3[0] = new SpanTermQuery(new Term(PayloadHelper.FieldName, "nine"));
        clauses3[1] = spanNearQuery2;
        clauses3[2] = spanNearQuery3;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses3, 6, false);
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 2, new int[] { 8, 8 });
        closeIndexReader.Dispose();
        directory.Dispose();
    }

    public virtual void TestShrinkToAfterShortestMatch()
    {
        Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Document doc = new Document();
        doc.Add(new TextField("content", new StringReader("a b c d e f g h i j a k")));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        IndexSearcher @is = NewSearcher(GetOnlyLeafReader(reader), false);
        writer.Dispose();
        SpanTermQuery stq1 = new SpanTermQuery(new Term("content", "a"));
        SpanTermQuery stq2 = new SpanTermQuery(new Term("content", "k"));
        SpanQuery[] sqs = new[]
        {
            stq1,
            stq2
        };
        SpanNearQuery snq = new SpanNearQuery(sqs, 1, true);
        VerifyingCollector collector = new VerifyingCollector();
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.CompleteNoScores, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
                {
                    collector.Reset();
                    spans.Collect(collector);
                    foreach (BytesRef payload in collector.payloads)
                    {
                        payloadSet.Add(Term.ToString(payload));
                    }
                }
            }
        }

        AssertEquals(2, payloadSet.Count);
        AssertTrue(payloadSet.Contains("a:Noise:10"));
        AssertTrue(payloadSet.Contains("k:Noise:11"));
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestShrinkToAfterShortestMatch2()
    {
        Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Document doc = new Document();
        doc.Add(new TextField("content", new StringReader("a b a d k f a h i k a k")));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        IndexSearcher @is = NewSearcher(GetOnlyLeafReader(reader), false);
        writer.Dispose();
        SpanTermQuery stq1 = new SpanTermQuery(new Term("content", "a"));
        SpanTermQuery stq2 = new SpanTermQuery(new Term("content", "k"));
        SpanQuery[] sqs = new[]
        {
            stq1,
            stq2
        };
        SpanNearQuery snq = new SpanNearQuery(sqs, 0, true);
        VerifyingCollector collector = new VerifyingCollector();
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.CompleteNoScores, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
                {
                    collector.Reset();
                    spans.Collect(collector);
                    foreach (BytesRef payload in collector.payloads)
                    {
                        payloadSet.Add(Term.ToString(payload));
                    }
                }
            }
        }

        AssertEquals(2, payloadSet.Count);
        AssertTrue(payloadSet.Contains("a:Noise:10"));
        AssertTrue(payloadSet.Contains("k:Noise:11"));
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestShrinkToAfterShortestMatch3()
    {
        Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Document doc = new Document();
        doc.Add(new TextField("content", new StringReader("j k a l f k k p a t a k l k t a")));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        IndexSearcher @is = NewSearcher(GetOnlyLeafReader(reader), false);
        writer.Dispose();
        SpanTermQuery stq1 = new SpanTermQuery(new Term("content", "a"));
        SpanTermQuery stq2 = new SpanTermQuery(new Term("content", "k"));
        SpanQuery[] sqs = new[]
        {
            stq1,
            stq2
        };
        SpanNearQuery snq = new SpanNearQuery(sqs, 0, true);
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.CompleteNoScores, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.Payloads);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        VerifyingCollector collector = new VerifyingCollector();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
                {
                    collector.Reset();
                    spans.Collect(collector);
                    foreach (BytesRef payload in collector.payloads)
                    {
                        payloadSet.Add(Term.ToString(payload));
                    }
                }
            }
        }

        AssertEquals(2, payloadSet.Count);
        if (Verbose)
        {
            foreach (string payload in payloadSet)
            {
                JavaSystem.Out.Println("match:" + payload);
            }
        }

        AssertTrue(payloadSet.Contains("a:Noise:10"));
        AssertTrue(payloadSet.Contains("k:Noise:11"));
        reader.Dispose();
        directory.Dispose();
    }

    internal class VerifyingCollector : ISpanCollector
    {
        internal IList<BytesRef> payloads = new List<BytesRef>();
        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            if (postings.GetPayload() != null)
            {
                payloads.Add(BytesRef.DeepCopyOf(postings.GetPayload()));
            }
        }

        public virtual void Reset()
        {
            payloads.Clear();
        }

        public virtual void Verify(int expectedLength, int expectedFirstByte)
        {
            foreach (BytesRef payload in payloads)
            {
                AssertEquals("Incorrect payload length", expectedLength, payload.length);
                AssertEquals("Incorrect first byte", expectedFirstByte, payload.bytes[0]);
            }
        }
    }

    private void CheckSpans(Lucene.Queries.Spans.Spans spans, int expectedNumSpans, int expectedNumPayloads, int expectedPayloadLength, int expectedFirstByte)
    {
        AssertTrue("spans is null and it shouldn't be", spans != null);
        // each position match should have a span associated with it, since there is just one underlying
        // term query, there should
        // only be one entry in the span
        VerifyingCollector collector = new VerifyingCollector();
        int seen = 0;
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
            {
                collector.Reset();
                spans.Collect(collector);
                collector.Verify(expectedPayloadLength, expectedFirstByte);
                AssertEquals("expectedNumPayloads", expectedNumPayloads, collector.payloads.Count);
                seen++;
            }
        }

        AssertEquals("expectedNumSpans", expectedNumSpans, seen);
    }

    private IndexSearcher GetSearcher()
    {
        directory = NewDirectory();
        string[] docs = new string[]
        {
            "xx rr yy mm  pp",
            "xx yy mm rr pp",
            "nopayload qq ss pp np",
            "one two three four five six seven eight nine ten eleven",
            "nine one two three four five six seven eight eleven ten"
        };
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new PayloadAnalyzer()).SetSimilarity(similarity));
        Document doc = null;
        for (int i = 0; i < docs.Length; i++)
        {
            doc = new Document();
            string docText = docs[i];
            doc.Add(NewTextField(PayloadHelper.FieldName, docText, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        closeIndexReader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(closeIndexReader, false);
        return searcher;
    }

    private void CheckSpans(Lucene.Queries.Spans.Spans spans, int numSpans, int[] numPayloads)
    {
        int cnt = 0;
        VerifyingCollector collector = new VerifyingCollector();
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("\nSpans Dump --");
                }

                collector.Reset();
                spans.Collect(collector);
                AssertEquals("payload size", numPayloads[cnt], collector.payloads.Count);
                cnt++;
            }
        }

        AssertEquals("expected numSpans", numSpans, cnt);
    }

    internal sealed class PayloadAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(result, new PayloadFilter(result));
        }
    }

    internal sealed class PayloadFilter : TokenFilter
    {
        internal HashSet<string> entities = new HashSet<string>();
        internal HashSet<string> nopayload = new HashSet<string>();
        internal int pos;
        internal IPayloadAttribute payloadAtt;
        internal ICharTermAttribute termAtt;
        internal IPositionIncrementAttribute posIncrAtt;
        public PayloadFilter(TokenStream input) : base(input)
        {
            pos = 0;
            entities.Add("xx");
            entities.Add("one");
            nopayload.Add("nopayload");
            nopayload.Add("np");
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                string token = termAtt.ToString();
                if (!nopayload.Contains(token))
                {
                    if (entities.Contains(token))
                    {
                        payloadAtt.SetPayload(new BytesRef(token + ":Entity:" + pos));
                    }
                    else
                    {
                        payloadAtt.SetPayload(new BytesRef(token + ":Noise:" + pos));
                    }
                }

                pos += posIncrAtt.GetPositionIncrement();
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            base.Reset();
            this.pos = 0;
        }
    }

    public sealed class TestPayloadAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(result, new PayloadFilter(result));
        }
    }
}
