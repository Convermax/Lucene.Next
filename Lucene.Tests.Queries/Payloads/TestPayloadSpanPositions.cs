using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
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
public class TestPayloadSpanPositions : LuceneTestCase
{
    internal class PayloadSpanCollector : SpanCollector
    {
        internal IList<BytesRef> payloads = new List<BytesRef>();
        public virtual void CollectLeaf(PostingsEnum postings, int position, Term term)
        {
            if (postings.GetPayload() != null)
                payloads.Add(BytesRef.DeepCopyOf(postings.GetPayload()));
        }

        public virtual void Reset()
        {
            payloads.Clear();
        }
    }

    public virtual void TestPayloadsPos0()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, new MockPayloadAnalyzer());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", new System.IO.StringReader("a a b c d e a f g h i j a b k k")));
        writer.AddDocument(doc);
        IndexReader readerFromWriter = writer.GetReader();
        LeafReader r = GetOnlyLeafReader(readerFromWriter);
        PostingsEnum tp = r.Postings(new Term("content", "a"), PostingsEnum.ALL);
        int count = 0;
        AssertTrue(tp.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        // "a" occurs 4 times
        AssertEquals(4, tp.Freq());
        AssertEquals(0, tp.NextPosition());
        AssertEquals(1, tp.NextPosition());
        AssertEquals(3, tp.NextPosition());
        AssertEquals(6, tp.NextPosition());
        // only one doc has "a"
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, tp.NextDoc());
        IndexSearcher @is = NewSearcher(GetOnlyLeafReader(readerFromWriter));
        SpanTermQuery stq1 = new SpanTermQuery(new Term("content", "a"));
        SpanTermQuery stq2 = new SpanTermQuery(new Term("content", "k"));
        SpanQuery[] sqs = new[]
        {
            stq1,
            stq2
        };
        SpanNearQuery snq = new SpanNearQuery(sqs, 30, false);
        count = 0;
        bool sawZero = false;
        if (VERBOSE)
        {
            DummySystem.@out.Println("\ngetPayloadSpans test");
        }

        PayloadSpanCollector collector = new PayloadSpanCollector();
        Lucene.Queries.Spans.Spans pspans = snq.CreateWeight(@is, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.PAYLOADS);
        while (pspans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
        {
            while (pspans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("doc " + pspans.DocID() + ": span " + pspans.StartPosition() + " to " + pspans.EndPosition());
                }

                collector.Reset();
                pspans.Collect(collector);
                sawZero |= pspans.StartPosition() == 0;
                foreach (BytesRef payload in collector.payloads)
                {
                    count++;
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  payload: " + Term.ToString(payload));
                    }
                }
            }
        }

        AssertTrue(sawZero);
        AssertEquals(8, count);
        // System.out.println("\ngetSpans test");
        Lucene.Queries.Spans.Spans spans = snq.CreateWeight(@is, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(@is.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        count = 0;
        sawZero = false;
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
            {
                count++;
                sawZero |= spans.StartPosition() == 0; // System.out.println(spans.storedFields().document() + " - " + spans.start() + " - " +
            // spans.end());
            }
        }

        AssertEquals(4, count);
        AssertTrue(sawZero);
        writer.Dispose();
        @is.GetIndexReader().Dispose();
        dir.Dispose();
    }
}