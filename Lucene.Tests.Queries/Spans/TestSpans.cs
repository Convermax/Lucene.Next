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
public class TestSpans : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Lucene.Store.Directory directory;
    public static readonly string field = "field";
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

    private string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy w3",
        "u2 u2 u1",
        "u2 xx u2 u1",
        "u2 u2 xx u1",
        "u2 xx u2 yy u1",
        "u2 xx u1 u2",
        "u2 u1 xx u2",
        "u1 u2 xx u2",
        "t1 t2 t1 t3 t2 t3",
        "s2 s1 s1 xx xx s2 xx s2 xx s1 xx xx xx xx xx s2 xx",
        "r1 s11",
        "r1 s21"
    };
    private void CheckHits(Query query, int[] results)
    {
		Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, field, searcher, results);
    }

    private void OrderedSlopTest3SQ(SpanQuery q1, SpanQuery q2, SpanQuery q3, int slop, int[] expectedDocs)
    {
        SpanQuery query = SpanTestUtil.SpanNearOrderedQuery(slop, q1, q2, q3);
        CheckHits(query, expectedDocs);
    }

    public virtual void OrderedSlopTest3(int slop, int[] expectedDocs)
    {
        OrderedSlopTest3SQ(SpanTermQuery(field, "w1"), SpanTermQuery(field, "w2"), SpanTermQuery(field, "w3"), slop, expectedDocs);
    }

    public virtual void OrderedSlopTest3Equal(int slop, int[] expectedDocs)
    {
        OrderedSlopTest3SQ(SpanTermQuery(field, "w1"), SpanTermQuery(field, "w3"), SpanTermQuery(field, "w3"), slop, expectedDocs);
    }

    public virtual void OrderedSlopTest1Equal(int slop, int[] expectedDocs)
    {
        OrderedSlopTest3SQ(SpanTermQuery(field, "u2"), SpanTermQuery(field, "u2"), SpanTermQuery(field, "u1"), slop, expectedDocs);
    }

    public virtual void TestSpanNearOrdered01()
    {
        OrderedSlopTest3(0, new int[] { 0 });
    }

    public virtual void TestSpanNearOrdered02()
    {
        OrderedSlopTest3(1, new int[] { 0, 1 });
    }

    public virtual void TestSpanNearOrdered03()
    {
        OrderedSlopTest3(2, new int[] { 0, 1, 2 });
    }

    public virtual void TestSpanNearOrdered04()
    {
        OrderedSlopTest3(3, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSpanNearOrdered05()
    {
        OrderedSlopTest3(4, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSpanNearOrderedEqual01()
    {
        OrderedSlopTest3Equal(0, new int[] { });
    }

    public virtual void TestSpanNearOrderedEqual02()
    {
        OrderedSlopTest3Equal(1, new int[] { 1 });
    }

    public virtual void TestSpanNearOrderedEqual03()
    {
        OrderedSlopTest3Equal(2, new int[] { 1 });
    }

    public virtual void TestSpanNearOrderedEqual04()
    {
        OrderedSlopTest3Equal(3, new int[] { 1, 3 });
    }

    public virtual void TestSpanNearOrderedEqual11()
    {
        OrderedSlopTest1Equal(0, new int[] { 4 });
    }

    public virtual void TestSpanNearOrderedEqual12()
    {
        OrderedSlopTest1Equal(0, new int[] { 4 });
    }

    public virtual void TestSpanNearOrderedEqual13()
    {
        OrderedSlopTest1Equal(1, new int[] { 4, 5, 6 });
    }

    public virtual void TestSpanNearOrderedEqual14()
    {
        OrderedSlopTest1Equal(2, new int[] { 4, 5, 6, 7 });
    }

    public virtual void TestSpanNearOrderedEqual15()
    {
        OrderedSlopTest1Equal(3, new int[] { 4, 5, 6, 7 });
    }

    public virtual void TestSpanNearOrderedOverlap()
    {
        SpanQuery query = SpanNearOrderedQuery(field, 1, "t1", "t2", "t3");
        Spans spans = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertEquals("first doc", 11, spans.NextDoc());
        AssertEquals("first start", 0, spans.NextStartPosition());
        AssertEquals("first end", 4, spans.EndPosition());
        AssertEquals("second start", 2, spans.NextStartPosition());
        AssertEquals("second end", 6, spans.EndPosition());
        AssertFinished(spans);
    }

    public virtual void TestSpanNearUnOrdered()
    {
        // See http://www.gossamer-threads.com/lists/lucene/java-dev/52270 for discussion about this
        // test
        SpanQuery senq = SpanNearUnorderedQuery(field, 0, "u1", "u2");
        Spans spans = senq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 4, 1, 3);
        AssertNext(spans, 5, 2, 4);
        AssertNext(spans, 8, 2, 4);
        AssertNext(spans, 9, 0, 2);
        AssertNext(spans, 10, 0, 2);
        AssertFinished(spans);
        senq = SpanTestUtil.SpanNearUnorderedQuery(1, senq, SpanTermQuery(field, "u2"));
        spans = senq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertNext(spans, 4, 0, 3);
        // unordered spans can be subsets
        AssertNext(spans, 4, 1, 3);
        AssertNext(spans, 5, 0, 4);
        AssertNext(spans, 5, 2, 4);
        AssertNext(spans, 8, 0, 4);
        AssertNext(spans, 8, 2, 4);
        AssertNext(spans, 9, 0, 2);
        AssertNext(spans, 9, 0, 4);
        AssertNext(spans, 10, 0, 2);
        AssertFinished(spans);
    }

    private Spans OrSpans(string[] terms)
    {
        return SpanOrQuery(field, terms).CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
    }

    public virtual void TestSpanOrEmpty()
    {
        Spans spans = OrSpans(new string[0]);
        AssertFinished(spans);
    }

    public virtual void TestSpanOrSingle()
    {
        Spans spans = OrSpans(new string[] { "w5" });
        AssertNext(spans, 0, 4, 5);
        AssertFinished(spans);
    }

    public virtual void TestSpanOrDouble()
    {
        Spans spans = OrSpans(new string[] { "w5", "yy" });
        AssertNext(spans, 0, 4, 5);
        AssertNext(spans, 2, 3, 4);
        AssertNext(spans, 3, 4, 5);
        AssertNext(spans, 7, 3, 4);
        AssertFinished(spans);
    }

    public virtual void TestSpanOrDoubleAdvance()
    {
        Spans spans = OrSpans(new string[] { "w5", "yy" });
        AssertEquals("initial advance", 3, spans.Advance(3));
        AssertNext(spans, 3, 4, 5);
        AssertNext(spans, 7, 3, 4);
        AssertFinished(spans);
    }

    public virtual void TestSpanOrUnused()
    {
        Spans spans = OrSpans(new string[] { "w5", "unusedTerm", "yy" });
        AssertNext(spans, 0, 4, 5);
        AssertNext(spans, 2, 3, 4);
        AssertNext(spans, 3, 4, 5);
        AssertNext(spans, 7, 3, 4);
        AssertFinished(spans);
    }

    public virtual void TestSpanOrTripleSameDoc()
    {
        Spans spans = OrSpans(new string[] { "t1", "t2", "t3" });
        AssertNext(spans, 11, 0, 1);
        AssertNext(spans, 11, 1, 2);
        AssertNext(spans, 11, 2, 3);
        AssertNext(spans, 11, 3, 4);
        AssertNext(spans, 11, 4, 5);
        AssertNext(spans, 11, 5, 6);
        AssertFinished(spans);
    }

    // LUCENE-1404
    private void AddDoc(Lucene.Index.IndexWriter writer, string id, string text)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", id, Field.Store.YES));
        doc.Add(NewTextField("text", text, Field.Store.YES));
        writer.AddDocument(doc);
    }

    // LUCENE-1404
    private long HitCount(IndexSearcher searcher, string word)
    {
        return searcher.Count(new TermQuery(new Term("text", word)));
    }

    // LUCENE-1404
    private SpanQuery CreateSpan(string value)
    {
        return SpanTermQuery("text", value);
    }

    // LUCENE-1404
    private SpanQuery CreateSpan(int slop, bool ordered, SpanQuery[] clauses)
    {
        if (ordered)
        {
            return SpanTestUtil.SpanNearOrderedQuery(slop, clauses);
        }
        else
        {
            return SpanTestUtil.SpanNearUnorderedQuery(slop, clauses);
        }
    }

    // LUCENE-1404
    private SpanQuery CreateSpan(int slop, bool ordered, string term1, string term2)
    {
        return CreateSpan(slop, ordered, new SpanQuery[] { CreateSpan(term1), CreateSpan(term2) });
    }

    // LUCENE-1404
    public virtual void TestNPESpanQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        // Add documents
        AddDoc(writer, "1", "the big dogs went running to the market");
        AddDoc(writer, "2", "the cat chased the mouse, then the cat ate the mouse quickly");
        // Commit
        writer.Dispose();
        // Get searcher
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        // Control (make sure docs indexed)
        AssertEquals(2, HitCount(searcher, "the"));
        AssertEquals(1, HitCount(searcher, "cat"));
        AssertEquals(1, HitCount(searcher, "dogs"));
        AssertEquals(0, HitCount(searcher, "rabbit"));
        // This throws exception (it shouldn't)
        AssertEquals(1, searcher.Search(CreateSpan(0, true, new SpanQuery[] { CreateSpan(4, false, "chased", "cat"), CreateSpan("ate") }), 10).totalHits.value);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSpanNotWithMultiterm()
    {
        SpanQuery q = SpanNotQuery(SpanTermQuery(field, "r1"), new SpanMultiTermQueryWrapper<PrefixQuery>(new PrefixQuery(new Term(field, "s1"))), 3, 3);
        CheckHits(q, new int[] { 14 });
        q = SpanNotQuery(SpanTermQuery(field, "r1"), new SpanMultiTermQueryWrapper<FuzzyQuery>(new FuzzyQuery(new Term(field, "s12"), 1, 2)), 3, 3);
        CheckHits(q, new int[] { 14 });
        q = SpanNotQuery(new SpanMultiTermQueryWrapper<PrefixQuery>(new PrefixQuery(new Term(field, "r"))), SpanTermQuery(field, "s21"), 3, 3);
        CheckHits(q, new int[] { 13 });
    }

    public virtual void TestSpanNots()
    {
        AssertEquals("SpanNotIncludeExcludeSame1", 0, SpanCount("s2", 0, "s2", 0, 0), 0);
        AssertEquals("SpanNotIncludeExcludeSame2", 0, SpanCount("s2", 0, "s2", 10, 10), 0);
        // focus on behind
        AssertEquals("SpanNotS2NotS1_6_0", 1, SpanCount("s2", 0, "s1", 6, 0));
        AssertEquals("SpanNotS2NotS1_5_0", 2, SpanCount("s2", 0, "s1", 5, 0));
        AssertEquals("SpanNotS2NotS1_3_0", 3, SpanCount("s2", 0, "s1", 3, 0));
        AssertEquals("SpanNotS2NotS1_2_0", 4, SpanCount("s2", 0, "s1", 2, 0));
        AssertEquals("SpanNotS2NotS1_0_0", 4, SpanCount("s2", 0, "s1", 0, 0));
        // focus on both
        AssertEquals("SpanNotS2NotS1_3_1", 2, SpanCount("s2", 0, "s1", 3, 1));
        AssertEquals("SpanNotS2NotS1_2_1", 3, SpanCount("s2", 0, "s1", 2, 1));
        AssertEquals("SpanNotS2NotS1_1_1", 3, SpanCount("s2", 0, "s1", 1, 1));
        AssertEquals("SpanNotS2NotS1_10_10", 0, SpanCount("s2", 0, "s1", 10, 10));
        // focus on ahead
        AssertEquals("SpanNotS1NotS2_10_10", 0, SpanCount("s1", 0, "s2", 10, 10));
        AssertEquals("SpanNotS1NotS2_0_1", 3, SpanCount("s1", 0, "s2", 0, 1));
        AssertEquals("SpanNotS1NotS2_0_2", 3, SpanCount("s1", 0, "s2", 0, 2));
        AssertEquals("SpanNotS1NotS2_0_3", 2, SpanCount("s1", 0, "s2", 0, 3));
        AssertEquals("SpanNotS1NotS2_0_4", 1, SpanCount("s1", 0, "s2", 0, 4));
        AssertEquals("SpanNotS1NotS2_0_8", 0, SpanCount("s1", 0, "s2", 0, 8));
        // exclude doesn't exist
        AssertEquals("SpanNotS1NotS3_8_8", 3, SpanCount("s1", 0, "s3", 8, 8));
        // include doesn't exist
        AssertEquals("SpanNotS3NotS1_8_8", 0, SpanCount("s3", 0, "s1", 8, 8));
        // Negative values
        AssertEquals("SpanNotS2S1NotXXNeg_0_0", 1, SpanCount("s2 s1", 10, "xx", 0, 0));
        AssertEquals("SpanNotS2S1NotXXNeg_1_1", 1, SpanCount("s2 s1", 10, "xx", -1, -1));
        AssertEquals("SpanNotS2S1NotXXNeg_0_2", 2, SpanCount("s2 s1", 10, "xx", 0, -2));
        AssertEquals("SpanNotS2S1NotXXNeg_1_2", 2, SpanCount("s2 s1", 10, "xx", -1, -2));
        AssertEquals("SpanNotS2S1NotXXNeg_2_1", 2, SpanCount("s2 s1", 10, "xx", -2, -1));
        AssertEquals("SpanNotS2S1NotXXNeg_3_1", 2, SpanCount("s2 s1", 10, "xx", -3, -1));
        AssertEquals("SpanNotS2S1NotXXNeg_1_3", 2, SpanCount("s2 s1", 10, "xx", -1, -3));
        AssertEquals("SpanNotS2S1NotXXNeg_2_2", 3, SpanCount("s2 s1", 10, "xx", -2, -2));
    }

    private int SpanCount(string include, int slop, string exclude, int pre, int post)
    {
        string[] includeTerms = include.SplitRegex(" +");
        SpanQuery iq = includeTerms.Length == 1 ? SpanTermQuery(field, include) : SpanNearOrderedQuery(field, slop, includeTerms);
        SpanQuery eq = SpanTermQuery(field, exclude);
        SpanQuery snq = SpanNotQuery(iq, eq, pre, post);
        Spans spans = snq.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        int i = 0;
        if (spans != null)
        {
            while (spans.NextDoc() != Spans.NO_MORE_DOCS)
            {
                while (spans.NextStartPosition() != Spans.NO_MORE_POSITIONS)
                {
                    i++;
                }
            }
        }

        return i;
    }
}