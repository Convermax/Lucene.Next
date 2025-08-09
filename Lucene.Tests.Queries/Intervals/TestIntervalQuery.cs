using static Lucene.Queries.Intervals.Intervals;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Intervals;
public class TestIntervalQuery : LuceneTestCase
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
        foreach (string docField in docFields)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField(field, docField, Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
    }
    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    private readonly string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3",
        "w1 xx w2 w4 yy w3",
        "w1 w3 xx w2 yy w3",
        "w2 w1",
        "w2 w1 w3 w2 w4",
        "coordinate genome mapping research",
        "coordinate genome research",
        "greater new york",
        "x x x x x intend x x x message x x x message x x x addressed x x",
        "issue with intervals queries from search engine. So it's a big issue for us as we need to do ordered searches. Thank you to help us concerning that issue",
        "場外好朋友",
        "alice bob alice alice carl alice bob alice carl"
    };
    private void CheckHits(Query query, int[] results)
    {
		Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, field, searcher, results);
    }

    public virtual void TestPhraseQuery()
    {
        CheckHits(new IntervalQuery(field, Intervals.Phrase(Intervals.Term("w1"), Intervals.Term("w2"))), new int[] { 0 });
    }

    public virtual void TestOrderedNearQueryWidth3()
    {
        CheckHits(new IntervalQuery(field, Intervals.Maxwidth(3, Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w2")))), new int[] { 0, 1, 2, 5 });
    }

    public virtual void TestOrderedNearQueryWidth4()
    {
        CheckHits(new IntervalQuery(field, Intervals.Maxwidth(4, Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w2")))), new int[] { 0, 1, 2, 3, 5 });
    }

    public virtual void TestOrderedNearQueryGaps1()
    {
        CheckHits(new IntervalQuery(field, Intervals.Maxgaps(1, Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w2")))), new int[] { 0, 1, 2, 5 });
    }

    public virtual void TestOrderedNearQueryGaps2()
    {
        CheckHits(new IntervalQuery(field, Intervals.Maxgaps(2, Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w2")))), new int[] { 0, 1, 2, 3, 5 });
    }

    public virtual void TestNestedOrderedNearQuery()
    {
        // onear/1(w1, onear/2(w2, w3))
        Query q = new IntervalQuery(field, Intervals.Ordered(Intervals.Term("w1"), Intervals.Maxwidth(3, Intervals.Ordered(Intervals.Term("w2"), Intervals.Term("w3")))));
        CheckHits(q, new int[] { 0, 1, 3 });
    }

    public virtual void TestUnorderedQuery()
    {
        Query q = new IntervalQuery(field, Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w3")));
        CheckHits(q, new int[] { 0, 1, 2, 3, 5 });
    }

    public virtual void TestNonOverlappingQuery()
    {
        Query q = new IntervalQuery(field, Intervals.NonOverlapping(Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w3")), Intervals.Unordered(Intervals.Term("w2"), Intervals.Term("w4"))));
        CheckHits(q, new int[] { 1, 3, 5 });
    }

    public virtual void TestFieldInToString()
    {
        IntervalQuery fieldW1 = new IntervalQuery(field, Intervals.Term("w1"));
        AssertTrue(fieldW1.ToString().Contains(field));
        string field2 = field + "2";
        IntervalQuery f2w1 = new IntervalQuery(field2, Intervals.Term("w1"));
        AssertTrue(f2w1.ToString().Contains(field2 + ":"));
        AssertFalse("suppress default field", f2w1.ToString(field2).Contains(field2));
        Explanation explain = searcher.Explain(new IntervalQuery(field, Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w2"))), searcher.Search(fieldW1, 1).scoreDocs[0].doc);
        AssertTrue(explain.ToString().Contains(field));
    }

    public virtual void TestNullConstructorArgs()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() => new IntervalQuery(null, Intervals.Term("z"))));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() => new IntervalQuery("field", null)));
    }

    public virtual void TestNotWithinQuery()
    {
        Query q = new IntervalQuery(field, Intervals.NotWithin(Intervals.Term("w1"), 1, Intervals.Term("w2")));
        CheckHits(q, new int[] { 1, 2, 3 });
    }

    public virtual void TestNotContainingQuery()
    {
        Query q = new IntervalQuery(field, Intervals.NotContaining(Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w2")), Intervals.Term("w3")));
        CheckHits(q, new int[] { 0, 2, 4, 5 });
    }

    public virtual void TestContainingQuery()
    {
        Query q = new IntervalQuery(field, Intervals.Containing(Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w2")), Intervals.Term("w3")));
        CheckHits(q, new int[] { 1, 3, 5 });
    }

    public virtual void TestContainedByQuery()
    {
        Query q = new IntervalQuery(field, Intervals.ContainedBy(Intervals.Term("w3"), Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w2"))));
        CheckHits(q, new int[] { 1, 3, 5 });
    }

    public virtual void TestNotContainedByQuery()
    {
        Query q = new IntervalQuery(field, Intervals.NotContainedBy(Intervals.Term("w2"), Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w4"))));
        CheckHits(q, new int[] { 1, 3, 4, 5 });
    }

    public virtual void TestNonExistentTerms()
    {
        Query q = new IntervalQuery(field, Intervals.Ordered(Intervals.Term("w0"), Intervals.Term("w2")));
        CheckHits(q, new int[] { });
    }

    public virtual void TestNestedOr()
    {
        Query q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("coordinate"), Intervals.Or(Intervals.Phrase("genome", "mapping"), Intervals.Term("genome")), Intervals.Term("research")));
        CheckHits(q, new int[] { 6, 7 });
    }

    public virtual void TestNestedOrWithGaps()
    {
        Query q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("coordinate"), Intervals.Or(Intervals.Term("genome"), Intervals.Extend(Intervals.Term("mapping"), 1, 0)), Intervals.Term("research")));
        CheckHits(q, new int[] { 6, 7 });
    }

    public virtual void TestNestedOrWithinDifference()
    {
        Query q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("coordinate"), Intervals.NotContaining(Intervals.Or(Intervals.Phrase("genome", "mapping"), Intervals.Term("genome")), Intervals.Term("wibble")), Intervals.Term("research")));
        CheckHits(q, new int[] { 6, 7 });
    }

    public virtual void TestNestedOrWithinConjunctionFilter()
    {
        Query q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("coordinate"), Intervals.Containing(Intervals.Or(Intervals.Phrase("genome", "mapping"), Intervals.Term("genome")), Intervals.Term("genome")), Intervals.Term("research")));
        CheckHits(q, new int[] { 6, 7 });
        q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("greater"), Intervals.Or(Intervals.Phrase("new", "york"), Intervals.Term("york"))));
        CheckHits(q, new int[] { 8 });
    }

    public virtual void TestUnordered()
    {
        Query q = new IntervalQuery(field, Intervals.Unordered(Intervals.Term("w1"), Intervals.Ordered(Intervals.Term("w3"), Intervals.Term("yy"))));
        CheckHits(q, new int[] { 3 });
    }

    public virtual void TestUnorderedNoOverlaps()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(3, Intervals.UnorderedNoOverlaps(Intervals.Term("addressed"), Intervals.Maxgaps(5, Intervals.UnorderedNoOverlaps(Intervals.Term("message"), Intervals.Maxgaps(3, Intervals.Unordered(Intervals.Term("intend"), Intervals.Term("message"))))))));
        CheckHits(q, new int[] { 9 });
        q = new IntervalQuery(field, Intervals.UnorderedNoOverlaps(Intervals.Term("w2"), Intervals.Or(Intervals.Term("w2"), Intervals.Term("w3"))));
        CheckHits(q, new int[] { 0, 1, 2, 3, 5 });
    }

    public virtual void TestNestedOrInUnorderedMaxGaps()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Or(Intervals.Term("coordinate"), Intervals.Phrase("coordinate", "genome")), Intervals.Term("research"))));
        CheckHits(q, new int[] { 6, 7 });
    }

    public virtual void TestUnorderedWithNoGap()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(0, Intervals.Unordered(Intervals.Term("w3"), Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w5")))));
        CheckHits(q, new int[] { 0 });
    }

    public virtual void TestOrderedWithGaps()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(1, Intervals.Ordered(Intervals.Term("issue"), Intervals.Term("search"), Intervals.Term("ordered"))));
        CheckHits(q, new int[] { });
    }

    public virtual void TestOrderedWithGaps2()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(1, Intervals.Ordered(Intervals.Term("alice"), Intervals.Term("bob"), Intervals.Term("carl"))));
        CheckHits(q, new int[] { 12 });
    }

    public virtual void TestOrderedWithNoGap()
    {
        Query q = new IntervalQuery(field, Intervals.Maxgaps(0, Intervals.Ordered(Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w4")), Intervals.Term("w5"))));
        CheckHits(q, new int[] { 0 });
    }

    public virtual void TestNestedOrInContainedBy()
    {
        Query q = new IntervalQuery(field, Intervals.ContainedBy(Intervals.Term("genome"), Intervals.Or(Intervals.Term("coordinate"), Intervals.Ordered(Intervals.Term("coordinate"), Intervals.Term("research")))));
        CheckHits(q, new int[] { 6, 7 });
    }

    public virtual void TestDefinedGaps()
    {
        Query q = new IntervalQuery(field, Intervals.Phrase(Intervals.Term("w1"), Intervals.Extend(Intervals.Term("w2"), 1, 0)));
        CheckHits(q, new int[] { 1, 2, 5 });
    }

    public virtual void TestScoring()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.Or(Intervals.Term("w1"), Intervals.Term("w2")), Intervals.Term("w3"));
        Query q = new IntervalQuery(field, source);
        TopDocs td = searcher.Search(q, 10);
        AssertEquals(5, td.totalHits.value);
        AssertEquals(1, td.scoreDocs[0].doc);
        AssertEquals(3, td.scoreDocs[1].doc);
        AssertEquals(0, td.scoreDocs[2].doc);
        AssertEquals(5, td.scoreDocs[3].doc);
        AssertEquals(2, td.scoreDocs[4].doc);
        Query boostQ = new BoostQuery(q, 2);
        TopDocs boostTD = searcher.Search(boostQ, 10);
        AssertEquals(5, boostTD.totalHits.value);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(td.scoreDocs[i].score * 2, boostTD.scoreDocs[i].score, 0);
        }

        // change the pivot - order should remain the same
        Query q1 = new IntervalQuery(field, source, 2);
        TopDocs td1 = searcher.Search(q1, 10);
        AssertEquals(5, td1.totalHits.value);
        // freq=pivot
        AssertEquals(0.5F, td1.scoreDocs[0].score, 0);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(td.scoreDocs[i].doc, td1.scoreDocs[i].doc);
        }

        // increase the exp, docs higher than pivot should get a higher score, and vice versa
        Query q2 = new IntervalQuery(field, source, 1.2F, 2F);
        TopDocs td2 = searcher.Search(q2, 10);
        AssertEquals(5, td2.totalHits.value);
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(td.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            if (i < 2)
            {
                AssertTrue(td.scoreDocs[i].score < td2.scoreDocs[i].score);
            }
            else
            {
                AssertTrue(td.scoreDocs[i].score > td2.scoreDocs[i].score);
            }
        }

        // check valid bounds
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new IntervalQuery(field, source, -1)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new IntervalQuery(field, source, 1, -1F)));
    }

    public virtual void TestAdvanceBehavior()
    {
        Query q = new IntervalQuery(field, Intervals.Containing(Intervals.Term("w1"), new OneTimeIntervalSource()));
        CheckHits(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestUnicodePrefix()
    {
        Query q = new IntervalQuery(field, Intervals.Prefix(new BytesRef("場")));
        CheckHits(q, new int[] { 11 });
    }

    public virtual void TestExtendDisjunctions()
    {
        Query q = new IntervalQuery(field, Or(Term("XXX"), Containing(Extend(Term("message"), 0, 10), Term("intend"))));
        CheckHits(q, new int[] { });
    }

    public virtual void TestEquality()
    {
        AssertEquals(new IntervalQuery("f", Intervals.Regexp(new BytesRef(".*foo"))), new IntervalQuery("f", Intervals.Regexp(new BytesRef(".*foo"))));
        AssertEquals(new IntervalQuery("f", Intervals.Prefix(new BytesRef("p"), 1)), new IntervalQuery("f", Intervals.Prefix(new BytesRef("p"), 1)));
        AssertEquals(new IntervalQuery("f", Intervals.FuzzyTerm("kot", 1)), new IntervalQuery("f", Intervals.FuzzyTerm("kot", 1)));
        AssertEquals(new IntervalQuery("f", Intervals.Wildcard(new BytesRef("*.txt"))), new IntervalQuery("f", Intervals.Wildcard(new BytesRef("*.txt"))));
        AssertEquals(new IntervalQuery("f", Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true)), new IntervalQuery("f", Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true)));
    }
}