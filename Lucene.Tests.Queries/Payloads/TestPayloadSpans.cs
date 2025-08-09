using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Queries.Payloads;
public class TestPayloadSpans : LuceneTestCase
{
    private IndexSearcher searcher;
    private Similarity similarity = new ClassicSimilarity();
    protected IndexReader indexReader;
    private IndexReader closeIndexReader;
    private Lucene.Store.Directory directory;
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
        stq = new SpanTermQuery(new Term(PayloadHelper.FIELD, "seventy"));
        spans = stq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 100, 1, 1, 1);
        stq = new SpanTermQuery(new Term(PayloadHelper.NO_PAYLOAD_FIELD, "seventy"));
        spans = stq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 100, 0, 0, 0);
    }

    public virtual void TestSpanFirst()
    {
        SpanQuery match;
        SpanFirstQuery sfq;
        match = new SpanTermQuery(new Term(PayloadHelper.FIELD, "one"));
        sfq = new SpanFirstQuery(match, 2);
        Lucene.Queries.Spans.Spans spans = sfq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        CheckSpans(spans, 109, 1, 1, 1);
        // Test more complicated subclause
        SpanQuery[] clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "hundred"));
        match = new SpanNearQuery(clauses, 0, true);
        sfq = new SpanFirstQuery(match, 2);
        CheckSpans(sfq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS), 100, 2, 1, 1);
        match = new SpanNearQuery(clauses, 0, false);
        sfq = new SpanFirstQuery(match, 2);
        CheckSpans(sfq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS), 100, 2, 1, 1);
    }

    public virtual void TestSpanNot()
    {
        SpanQuery[] clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "three"));
        SpanQuery spq = new SpanNearQuery(clauses, 5, true);
        SpanNotQuery snq = new SpanNotQuery(spq, new SpanTermQuery(new Term(PayloadHelper.FIELD, "two")));
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new PayloadAnalyzer()).SetSimilarity(similarity));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField(PayloadHelper.FIELD, "one two three one four three", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader reader = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        CheckSpans(snq.CreateWeight(NewSearcher(reader, false), ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(reader.Leaves()[0], SpanWeight.Postings.PAYLOADS), 1, new int[] { 2 });
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNestedSpans()
    {
        SpanTermQuery stq;
        Lucene.Queries.Spans.Spans spans;
        IndexSearcher searcher = GetSearcher();
        stq = new SpanTermQuery(new Term(PayloadHelper.FIELD, "mark"));
        spans = stq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertNull(spans);
        SpanQuery[] clauses = new SpanQuery[3];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "rr"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "yy"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "xx"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 12, false);
        spans = spanNearQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 2, new int[] { 3, 3 });
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "xx"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "rr"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "yy"));
        spanNearQuery = new SpanNearQuery(clauses, 6, true);
        spans = spanNearQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 1, new int[] { 3 });
        clauses = new SpanQuery[2];
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "xx"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "rr"));
        spanNearQuery = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "yy"));
        clauses2[1] = spanNearQuery;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses2, 6, false);
        // yy within 6 of xx within 6 of rr
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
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
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "nopayload"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "qq"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "ss"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "pp"));
        clauses2[1] = spanNearQuery;
        SpanNearQuery snq = new SpanNearQuery(clauses2, 6, false);
        SpanQuery[] clauses3 = new SpanQuery[2];
        clauses3[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "np"));
        clauses3[1] = snq;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses3, 6, false);
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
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
        clauses[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "one"));
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "two"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "three"));
        SpanNearQuery spanNearQuery = new SpanNearQuery(clauses, 5, true);
        clauses = new SpanQuery[3];
        clauses[0] = spanNearQuery;
        clauses[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "five"));
        clauses[2] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "six"));
        SpanNearQuery spanNearQuery2 = new SpanNearQuery(clauses, 6, true);
        SpanQuery[] clauses2 = new SpanQuery[2];
        clauses2[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "eleven"));
        clauses2[1] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "ten"));
        SpanNearQuery spanNearQuery3 = new SpanNearQuery(clauses2, 2, false);
        SpanQuery[] clauses3 = new SpanQuery[3];
        clauses3[0] = new SpanTermQuery(new Term(PayloadHelper.FIELD, "nine"));
        clauses3[1] = spanNearQuery2;
        clauses3[2] = spanNearQuery3;
        SpanNearQuery nestedSpanNearQuery = new SpanNearQuery(clauses3, 6, false);
        spans = nestedSpanNearQuery.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        CheckSpans(spans, 2, new int[] { 8, 8 });
        closeIndexReader.Dispose();
        directory.Dispose();
    }

    public virtual void TestShrinkToAfterShortestMatch()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", new System.IO.StringReader("a b c d e f g h i j a k")));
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
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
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
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", new System.IO.StringReader("a b a d k f a h i k a k")));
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
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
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
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new TestPayloadAnalyzer()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", new System.IO.StringReader("j k a l f k k p a t a k l k t a")));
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
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        TopDocs topDocs = @is.Search(snq, 1);
        HashSet<string> payloadSet = new HashSet<string>();
        VerifyingCollector collector = new VerifyingCollector();
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
            {
                while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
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
        if (VERBOSE)
        {
            foreach (string payload in payloadSet)
            {
                DummySystem.@out.Println("match:" + payload);
            }
        }

        AssertTrue(payloadSet.Contains("a:Noise:10"));
        AssertTrue(payloadSet.Contains("k:Noise:11"));
        reader.Dispose();
        directory.Dispose();
    }

    internal class VerifyingCollector : SpanCollector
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
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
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
        Lucene.Document.Document doc = null;
        for (int i = 0; i < docs.Length; i++)
        {
            doc = new Lucene.Document.Document();
            string docText = docs[i];
            doc.Add(NewTextField(PayloadHelper.FIELD, docText, Field.Store.YES));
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
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nSpans Dump --");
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
            Tokenizer result = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(result, new PayloadFilter(result));
        }
    }

    internal sealed class PayloadFilter : TokenFilter
    {
        internal HashSet<string> entities = new HashSet<string>();
        internal HashSet<string> nopayload = new HashSet<string>();
        internal int pos;
        internal PayloadAttribute payloadAtt;
        internal CharTermAttribute termAtt;
        internal PositionIncrementAttribute posIncrAtt;
        public PayloadFilter(TokenStream input) : base(input)
        {
            pos = 0;
            entities.Add("xx");
            entities.Add("one");
            nopayload.Add("nopayload");
            nopayload.Add("np");
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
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
            Tokenizer result = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(result, new PayloadFilter(result));
        }
    }
}