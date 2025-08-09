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
public class TestSpanContainQuery : LuceneTestCase
{
    internal IndexSearcher searcher;
    internal IndexReader reader;
    internal Lucene.Store.Directory directory;
    internal static readonly string field = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < docFields.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField(field, docFields[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
    }
    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    internal string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy w3"
    };
    internal virtual void CheckHits(Query query, int[] results)
    {
        Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, field, searcher, results);
    }

    internal virtual Spans MakeSpans(SpanQuery sq)
    {
        return sq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
    }

    internal virtual void TstEqualSpans(string mes, SpanQuery expectedQ, SpanQuery actualQ)
    {
        Spans expected = MakeSpans(expectedQ);
        Spans actual = MakeSpans(actualQ);
        TstEqualSpans(mes, expected, actual);
    }

    internal virtual void TstEqualSpans(string mes, Spans expected, Spans actual)
    {
        while (expected.NextDoc() != Spans.NO_MORE_DOCS)
        {
            AssertEquals(expected.DocID(), actual.NextDoc());
            AssertEquals(expected.DocID(), actual.DocID());
            while (expected.NextStartPosition() != Spans.NO_MORE_POSITIONS)
            {
                AssertEquals(expected.StartPosition(), actual.NextStartPosition());
                AssertEquals("start", expected.StartPosition(), actual.StartPosition());
                AssertEquals("end", expected.EndPosition(), actual.EndPosition());
            }
        }
    }

    public virtual void TestSpanContainTerm()
    {
        SpanQuery stq = SpanTermQuery(field, "w3");
        SpanQuery containingQ = SpanContainingQuery(stq, stq);
        SpanQuery containedQ = SpanWithinQuery(stq, stq);
        TstEqualSpans("containing", stq, containingQ);
        TstEqualSpans("containing", stq, containedQ);
    }

    public virtual void TestSpanContainPhraseBothWords()
    {
        string w2 = "w2";
        string w3 = "w3";
        SpanQuery phraseQ = SpanNearOrderedQuery(field, 0, w2, w3);
        SpanQuery w23 = SpanOrQuery(field, w2, w3);
        SpanQuery containingPhraseOr = SpanContainingQuery(phraseQ, w23);
        SpanQuery containedPhraseOr = SpanWithinQuery(phraseQ, w23);
        TstEqualSpans("containing phrase or", phraseQ, containingPhraseOr);
        Spans spans = MakeSpans(containedPhraseOr);
        AssertNext(spans, 0, 1, 2);
        AssertNext(spans, 0, 2, 3);
        AssertNext(spans, 1, 2, 3);
        AssertNext(spans, 1, 3, 4);
        AssertFinished(spans);
    }

    public virtual void TestSpanContainPhraseFirstWord()
    {
        string w2 = "w2";
        string w3 = "w3";
        SpanQuery stqw2 = SpanTermQuery(field, w2);
        SpanQuery phraseQ = SpanNearOrderedQuery(field, 0, w2, w3);
        SpanQuery containingPhraseW2 = SpanContainingQuery(phraseQ, stqw2);
        SpanQuery containedPhraseW2 = SpanWithinQuery(phraseQ, stqw2);
        TstEqualSpans("containing phrase w2", phraseQ, containingPhraseW2);
        Spans spans = MakeSpans(containedPhraseW2);
        AssertNext(spans, 0, 1, 2);
        AssertNext(spans, 1, 2, 3);
        AssertFinished(spans);
    }

    public virtual void TestSpanContainPhraseSecondWord()
    {
        string w2 = "w2";
        string w3 = "w3";
        SpanQuery stqw3 = SpanTermQuery(field, w3);
        SpanQuery phraseQ = SpanNearOrderedQuery(field, 0, w2, w3);
        SpanQuery containingPhraseW3 = SpanContainingQuery(phraseQ, stqw3);
        SpanQuery containedPhraseW3 = SpanWithinQuery(phraseQ, stqw3);
        TstEqualSpans("containing phrase w3", phraseQ, containingPhraseW3);
        Spans spans = MakeSpans(containedPhraseW3);
        AssertNext(spans, 0, 2, 3);
        AssertNext(spans, 1, 3, 4);
        AssertFinished(spans);
    }
}