using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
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
public class TestIntervals : LuceneTestCase
{
    //   0         1         2         3         4         5         6         7         8         9
    //
    // 012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789
    private static readonly string[] field1_docs = new[]
    {
        "Nothing of interest to anyone here",
        "Pease porridge hot, pease porridge cold, pease porridge in the pot nine days old.  Some like it hot, some like it cold, some like it in the pot nine days old",
        "Pease porridge cold, pease porridge hot, pease porridge in the pot twelve days old.  Some like it cold, some like it hot, some like it in the fraggle",
        "Nor here, nowt hot going on in pease this one",
        "Pease porridge hot, pease porridge cold, pease porridge in the pot nine years old.  Some like it hot, some like it twelve",
        "Porridge is great",
        ""
    };
    //   0         1         2         3         4         5         6         7         8         9
    //
    // 012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789
    private static readonly string[] field2_docs = new[]
    {
        "In Xanadu did Kubla Khan a stately pleasure dome decree",
        "Where Alph the sacred river ran through caverns measureless to man",
        "a b a c b a b c",
        "So thrice five miles of fertile ground",
        "Pease hot porridge porridge",
        "w1 w2 w3 w4 w1 w6 w3 w8 w4 w7 w1 w6",
        "the quick brown fox jumps over the lazy dog"
    };
    private static Lucene.Store.Directory directory;
    private static IndexSearcher searcher;
    private static readonly Analyzer analyzer = new StandardAnalyzer(CharArraySet.EMPTY_SET);
    private static readonly FieldType FIELD_TYPE = new FieldType(TextField.TYPE_STORED);
    static TestIntervals()
    {
        FIELD_TYPE.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
    }

    public TestIntervals()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < field1_docs.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new Lucene.Document.Field("field1", field1_docs[i], FIELD_TYPE));
            doc.Add(new Lucene.Document.Field("field2", field2_docs[i], FIELD_TYPE));
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            doc.Add(new NumericDocValuesField("id", i));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        searcher = new IndexSearcher(DirectoryReader.Open(directory));
    }
    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(searcher.GetIndexReader(), directory);
    }

    /// <summary>
    /// </summary>
    /// <param name = "expectedIntervals">An array of expected position intervals for each document. Each
    ///     sub-array contains a number of pairs corresponding to (start, end) positions of each
    ///     interval.</param>
    private void CheckIntervals(IntervalsSource source, string field, int expectedMatchCount, int[][] expectedIntervals)
    {
        int matchedDocs = 0;
        foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
        {
            AssertNull(source.Intervals(field + "fake", ctx));
            NumericDocValues ids = DocValues.GetNumeric(ctx.Reader(), "id");
            IntervalIterator intervals = source.Intervals(field, ctx);
            if (intervals == null)
            {
                continue;
            }

            for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
            {
                ids.Advance(doc);
                MatchesIterator mi = source.Matches(field, ctx, doc);
                int id = (int)(ids.LongValue());
                if (intervals.DocID() == doc || (intervals.DocID() < doc && intervals.Advance(doc) == doc))
                {
                    int i = 0, pos;
                    AssertEquals(-1, intervals.Start());
                    AssertEquals(-1, intervals.End());
                    while ((pos = intervals.NextInterval()) != IntervalIterator.NO_MORE_INTERVALS)
                    {
                        if (i >= expectedIntervals[id].Length)
                        {
                            Fail("Unexpected match in doc " + id + ": " + intervals);
                        }

                        AssertEquals(source + ": wrong start value in doc " + id, expectedIntervals[id][i], pos);
                        AssertEquals("start() != pos returned from nextInterval()", expectedIntervals[id][i], intervals.Start());
                        AssertEquals("Wrong end value in doc " + id, expectedIntervals[id][i + 1], intervals.End());
                        i += 2;
                        AssertTrue(mi.Next());
                        AssertEquals(source + ": wrong start value in match in doc " + id, intervals.Start(), mi.StartPosition());
                        AssertEquals(source + ": wrong end value in match in doc " + id, intervals.End(), mi.EndPosition());
                    }

                    AssertEquals(source + ": wrong number of endpoints in doc " + id, expectedIntervals[id].Length, i);
                    AssertEquals(IntervalIterator.NO_MORE_INTERVALS, intervals.Start());
                    AssertEquals(IntervalIterator.NO_MORE_INTERVALS, intervals.End());
                    if (i > 0)
                    {
                        matchedDocs++;
                        AssertFalse(mi.Next());
                    }
                    else
                    {
                        AssertNull("Expected null matches iterator on doc " + id, mi);
                    }
                }
                else
                {
                    // Assume empty matches if the expected array of IDs is shorter
                    // than the number of docs.
                    if (expectedIntervals.Length > id)
                    {
                        AssertEquals(0, expectedIntervals[id].Length);
                    }

                    AssertNull(mi);
                }
            }
        }

        AssertEquals(expectedMatchCount, matchedDocs);
    }

    private void CheckVisits(IntervalsSource source, int expectedVisitCount, params string[] expectedTerms)
    {
        HashSet<string> actualTerms = new HashSet<string>();
        int[] visitedSources = new int[1];
        source.Visit("field", new AnonymousQueryVisitor(visitedSources, actualTerms));
        HashSet<string> expectedSet = new HashSet<string>(DummyArrays.AsList(expectedTerms));
        expectedSet.RemoveAll(actualTerms);
        actualTerms.RemoveAll(DummyArrays.AsList(expectedTerms));
        AssertEquals(expectedVisitCount, visitedSources[0]);
        AssertTrue("Unexpected terms collected: " + actualTerms, actualTerms.IsEmpty());
        AssertTrue("Missing expected terms: " + expectedSet, expectedSet.IsEmpty());
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        private int[] visitedSources;
        private HashSet<string> actualTerms;

        public AnonymousQueryVisitor(int[] visitedSources, HashSet<string> actualTerms)
        {
            this.visitedSources = visitedSources;
            this.actualTerms = actualTerms;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            visitedSources[0]++;
            actualTerms.AddAll(terms.Select(t => t.Text()).ToList());
        }

        public override void VisitLeaf(Query query)
        {
            visitedSources[0]++;
            base.VisitLeaf(query);
        }

        public override QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
        {
            visitedSources[0]++;
            return base.GetSubVisitor(occur, parent);
        }
    }

    private MatchesIterator GetMatches(IntervalsSource source, int doc, string field)
    {
        int ord = ReaderUtil.SubIndex(doc, searcher.GetIndexReader().Leaves());
        LeafReaderContext ctx = searcher.GetIndexReader().Leaves()[ord];
        return source.Matches(field, ctx, doc - ctx.docBase);
    }

    private void AssertMatch(MatchesIterator mi, int start, int end, int startOffset, int endOffset)
    {
        AssertTrue(mi.Next());
        AssertEquals("Start position", start, mi.StartPosition());
        AssertEquals("End position", end, mi.EndPosition());
        AssertEquals("Start offset", startOffset, mi.StartOffset());
        AssertEquals("End offset", endOffset, mi.EndOffset());
    }

    private void AssertGaps(IntervalsSource source, int doc, string field, int[] expectedGaps)
    {
        int ord = ReaderUtil.SubIndex(doc, searcher.GetIndexReader().Leaves());
        LeafReaderContext ctx = searcher.GetIndexReader().Leaves()[ord];
        IntervalIterator it = source.Intervals(field, ctx);
        doc = doc - ctx.docBase;
        AssertEquals(doc, it.Advance(doc));
        foreach (int expectedGap in expectedGaps)
        {
            if (it.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
            {
                Fail("Unexpected interval " + it);
            }

            AssertEquals(expectedGap, it.Gaps());
        }
    }

    public virtual void TestIntervalsOnFieldWithNoPositions()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => Intervals.Term("wibble").Intervals("id", searcher.GetIndexReader().Leaves()[0])));
        AssertEquals("Cannot create an IntervalIterator over field id because it has no indexed positions", e.GetMessage());
    }

    public virtual void TestExtends()
    {
        IntervalsSource source = Intervals.Extend(Intervals.Term("fox"), 1, 2);
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new[] { 2, 5 } });
        MatchesIterator mi = GetMatches(source, 6, "field2");
        // LUCENE-10229: we can't report offsets for the "extended" position range because this
        // information
        // is not available from term positions index alone. Report the truth (-1 - not available).
        AssertMatch(mi, 2, 5, -1, -1);
    }

    public virtual void TestTermQueryIntervals()
    {
        IntervalsSource source = Intervals.Term("porridge");
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 1, 1, 4, 4, 7, 7 }, new[] { 1, 1, 4, 4, 7, 7 }, new int[] { }, new[] { 1, 1, 4, 4, 7, 7 }, new[] { 0, 0 } });
        AssertNull(GetMatches(source, 0, "field1"));
        AssertNull(GetMatches(source, 2, "no_such_field"));
        MatchesIterator mi = GetMatches(source, 2, "field1");
        AssertMatch(mi, 1, 1, 6, 14);
        TermQuery porridge = new TermQuery(new Term("field1", "porridge"));
        AssertEquals(porridge, mi.GetQuery());
        AssertMatch(mi, 4, 4, 27, 35);
        AssertEquals(porridge, mi.GetQuery());
        AssertMatch(mi, 7, 7, 47, 55);
        AssertEquals(porridge, mi.GetQuery());
        AssertFalse(mi.Next());
        AssertEquals(1, source.MinExtent());
        CheckVisits(source, 1, "porridge");
    }

    public virtual void TestOrderedNearIntervals()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("hot"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 2, 6, 17 }, new[] { 3, 5, 6, 21 }, new int[] { }, new[] { 0, 2, 6, 17 }, new int[] { } });
        AssertNull(GetMatches(source, 3, "field1"));
        MatchesIterator mi = GetMatches(source, 4, "field1");
        AssertMatch(mi, 0, 2, 0, 18);
        MatchesIterator sub = mi.GetSubMatches();
        AssertMatch(sub, 0, 0, 0, 5);
        AssertMatch(sub, 2, 2, 15, 18);
        AssertFalse(sub.Next());
        AssertMatch(mi, 6, 17, 41, 100);
        sub = mi.GetSubMatches();
        AssertMatch(sub, 6, 6, 41, 46);
        AssertMatch(sub, 17, 17, 97, 100);
        AssertFalse(sub.Next());
        AssertFalse(mi.Next());
        AssertEquals(2, source.MinExtent());
        CheckVisits(source, 3, "pease", "hot");
    }

    public virtual void TestOrderedNearWithDuplicates()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("pease"), Intervals.Term("porridge"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 4, 3, 7 }, new[] { 0, 4, 3, 7 }, new int[] { }, new[] { 0, 4, 3, 7 }, new int[] { } });
        AssertGaps(source, 1, "field1", new int[] { 2, 2 });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 4, 0, 34);
        MatchesIterator sub = mi.GetSubMatches();
        AssertNotNull(sub);
        AssertMatch(sub, 0, 0, 0, 5);
        AssertMatch(sub, 3, 3, 20, 25);
        AssertMatch(sub, 4, 4, 26, 34);
        AssertMatch(mi, 3, 7, 20, 55);
        AssertFalse(mi.Next());
    }

    public virtual void TestPhraseIntervals()
    {
        IntervalsSource source = Intervals.Phrase("pease", "porridge");
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 1, 3, 4, 6, 7 }, new[] { 0, 1, 3, 4, 6, 7 }, new int[] { }, new[] { 0, 1, 3, 4, 6, 7 }, new int[] { } });
        AssertNull(GetMatches(source, 0, "field1"));
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 1, 0, 14);
        AssertMatch(mi, 3, 4, 20, 34);
        MatchesIterator sub = mi.GetSubMatches();
        AssertMatch(sub, 3, 3, 20, 25);
        AssertEquals(new TermQuery(new Term("field1", "pease")), sub.GetQuery());
        AssertMatch(sub, 4, 4, 26, 34);
        AssertEquals(new TermQuery(new Term("field1", "porridge")), sub.GetQuery());
        AssertFalse(sub.Next());
        AssertMatch(mi, 6, 7, 41, 55);
        sub = mi.GetSubMatches();
        AssertTrue(sub.Next());
        AssertEquals(new TermQuery(new Term("field1", "pease")), sub.GetQuery());
        AssertTrue(sub.Next());
        AssertEquals(new TermQuery(new Term("field1", "porridge")), sub.GetQuery());
        AssertFalse(sub.Next());
        AssertEquals(2, source.MinExtent());
        CheckVisits(source, 3, "pease", "porridge");
    }

    public virtual void TestUnorderedNearIntervals()
    {
        IntervalsSource source = Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("hot"));
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 0, 2, 2, 3, 6, 17 }, new[] { 3, 5, 5, 6, 6, 21 }, new[] { 3, 7 }, new[] { 0, 2, 2, 3, 6, 17 }, new int[] { } });
        AssertNull(GetMatches(source, 0, "field1"));
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 2, 0, 18);
        AssertMatch(mi, 2, 3, 15, 25);
        AssertMatch(mi, 6, 17, 41, 99);
        MatchesIterator sub = mi.GetSubMatches();
        AssertMatch(sub, 6, 6, 41, 46);
        AssertMatch(sub, 17, 17, 96, 99);
        AssertFalse(sub.Next());
        AssertFalse(mi.Next());
        AssertGaps(source, 1, "field1", new int[] { 1, 0, 10 });
        AssertEquals(2, source.MinExtent());
        CheckVisits(source, 3, "pease", "hot");
    }

    public virtual void TestUnorderedWithRepeats()
    {
        IntervalsSource source = Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("pease"), Intervals.Term("hot"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 3, 2, 6, 3, 17 }, new[] { 0, 5, 3, 6 }, new int[] { }, new[] { 0, 3, 2, 6, 3, 17 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 3, 0, 25);
        MatchesIterator sub = mi.GetSubMatches();
        AssertNotNull(sub);
        AssertMatch(sub, 0, 0, 0, 5);
        AssertMatch(sub, 2, 2, 15, 18);
        AssertMatch(sub, 3, 3, 20, 25);
    }

    public virtual void TestUnorderedWithRepeatsAndMaxGaps()
    {
        IntervalsSource source = Intervals.Maxgaps(2, Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("pease"), Intervals.Term("hot")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 3, 2, 6 }, new[] { 3, 6 }, new int[] { }, new[] { 0, 3, 2, 6 }, new int[] { } });
    }

    public virtual void TestIntervalDisjunctionToStringStability()
    {
        /*
         Sanity check that the subclauses of a disjunction are presented in sorted order via the toString() method.
         The exact order is irrelevant, but ensuring stability of output makes the output more useful; e.g., for external
         comparison across different JVMs, etc...
         */
        int size = Random().NextInt(22) + 4; // ensure a reasonably large minimum number of clauses
        string[] terms = new string[size];
        for (int i = 0; i < size; i++)
        {
            terms[i] = ((char)(('a' + i))).ToString();
        }

        string expected = DummyArrays.Stream(terms).Collect(Collectors.Joining(",", "or(", ")"));
        /*
         NOTE: shuffling below shouldn't matter at the moment (because the disjunction subSources are destined for a
         HashMap, so will be reordered anyway); but it might matter if the internal implementation of
         DisjunctionIntervalsSource changes.
         */
        Collections.Shuffle(DummyArrays.AsList(terms), Random());
        IntervalsSource source = Intervals.Or(DummyArrays.Stream(terms).Map(Intervals.Term).ToArray());
        AssertEquals(expected, source.ToString());
    }

    public virtual void TestIntervalDisjunction()
    {
        IntervalsSource source = Intervals.Or(Intervals.Term("pease"), Intervals.Term("hot"), Intervals.Term("notMatching"));
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 0, 0, 2, 2, 3, 3, 6, 6, 17, 17 }, new[] { 0, 0, 3, 3, 5, 5, 6, 6, 21, 21 }, new[] { 3, 3, 7, 7 }, new[] { 0, 0, 2, 2, 3, 3, 6, 6, 17, 17 }, new int[] { } });
        AssertNull(GetMatches(source, 0, "field1"));
        MatchesIterator mi = GetMatches(source, 3, "field1");
        AssertMatch(mi, 3, 3, 15, 18);
        AssertEquals(new TermQuery(new Term("field1", "hot")), mi.GetQuery());
        AssertNull(mi.GetSubMatches());
        AssertMatch(mi, 7, 7, 31, 36);
        AssertEquals(new TermQuery(new Term("field1", "pease")), mi.GetQuery());
        AssertNull(mi.GetSubMatches());
        AssertFalse(mi.Next());
        AssertEquals(1, source.MinExtent());
        CheckVisits(source, 4, "pease", "hot", "notMatching");
    }

    public virtual void TestCombinationDisjunction()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.Or(Intervals.Term("alph"), Intervals.Term("sacred")), Intervals.Term("measureless"));
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new[] { 3, 8 }, new int[] { }, new int[] { }, new int[] { }, new int[] { } });
        AssertEquals(2, source.MinExtent());
        CheckVisits(source, 5, "alph", "sacred", "measureless");
    }

    public virtual void TestNesting()
    {
        IntervalsSource source = Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("porridge"), Intervals.Or(Intervals.Term("hot"), Intervals.Term("cold")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 2, 1, 3, 2, 4, 3, 5, 4, 6, 5, 7, 6, 17 }, new[] { 0, 2, 1, 3, 2, 4, 3, 5, 4, 6, 5, 7, 6, 17 }, new int[] { }, new[] { 0, 2, 1, 3, 2, 4, 3, 5, 4, 6, 5, 7, 6, 17 }, new int[] { } });
        AssertEquals(3, source.MinExtent());
        AssertNull(GetMatches(source, 0, "field1"));
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 2, 0, 18);
        AssertMatch(mi, 1, 3, 6, 25);
        AssertMatch(mi, 2, 4, 15, 34);
        AssertMatch(mi, 3, 5, 20, 39);
        MatchesIterator sub = mi.GetSubMatches();
        AssertMatch(sub, 3, 3, 20, 25);
        AssertMatch(sub, 4, 4, 26, 34);
        AssertMatch(sub, 5, 5, 35, 39);
        AssertFalse(sub.Next());
        AssertMatch(mi, 4, 6, 26, 46);
        AssertMatch(mi, 5, 7, 35, 55);
        AssertMatch(mi, 6, 17, 41, 99);
        AssertFalse(mi.Next());
        AssertGaps(source, 1, "field1", new int[] { 0, 0, 0, 0, 0, 0, 9 });
    }

    public virtual void TestOffsetIntervals()
    {
        IntervalsSource source = Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("porridge"), Intervals.Or(Intervals.Term("hot"), Intervals.Term("cold")));
        IntervalsSource before = new OffsetIntervalsSource(source, true);
        CheckIntervals(before, "field1", 3, new int[][] { new int[] { }, new[] { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 }, new[] { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 }, new int[] { }, new[] { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 }, new int[] { } });
        IntervalsSource after = new OffsetIntervalsSource(source, false);
        CheckIntervals(after, "field1", 3, new int[][] { new int[] { }, new[] { 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 18, 18 }, new[] { 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 18, 18 }, new int[] { }, new[] { 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 18, 18 }, new int[] { } });
        CheckVisits(before, 7, "pease", "porridge", "hot", "cold");
    }

    public virtual void TestNesting2()
    {
        IntervalsSource source = Intervals.Unordered(Intervals.Ordered(Intervals.Term("like"), Intervals.Term("it"), Intervals.Term("cold")), Intervals.Term("pease"));
        CheckIntervals(source, "field1", 2, new int[][] { new int[] { }, new[] { 6, 21 }, new[] { 6, 17 }, new int[] { }, new int[] { }, new int[] { } });
        AssertNull(GetMatches(source, 0, "field1"));
        MatchesIterator it = GetMatches(source, 1, "field1");
        AssertMatch(it, 6, 21, 41, 118);
        MatchesIterator sub = it.GetSubMatches();
        AssertMatch(sub, 6, 6, 41, 46);
        AssertEquals(new TermQuery(new Term("field1", "pease")), sub.GetQuery());
        AssertMatch(sub, 19, 19, 106, 110);
        AssertEquals(new TermQuery(new Term("field1", "like")), sub.GetQuery());
        AssertMatch(sub, 20, 20, 111, 113);
        AssertEquals(new TermQuery(new Term("field1", "it")), sub.GetQuery());
        AssertMatch(sub, 21, 21, 114, 118);
        AssertEquals(new TermQuery(new Term("field1", "cold")), sub.GetQuery());
        AssertFalse(sub.Next());
        AssertFalse(it.Next());
        AssertEquals(4, source.MinExtent());
    }

    public virtual void TestInterleavedOrdered()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("c"));
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new int[] { }, new[] { 0, 3, 5, 7 }, new int[] { }, new int[] { }, new int[] { } });
        AssertGaps(source, 2, "field2", new int[] { 1, 0 });
    }

    public virtual void TestUnorderedDistinct()
    {
        CheckIntervals(Intervals.UnorderedNoOverlaps(Intervals.Term("pease"), Intervals.Term("pease")), "field1", 3, new int[][] { new int[] { }, new[] { 0, 3, 3, 6 }, new[] { 0, 3, 3, 6 }, new int[] { }, new[] { 0, 3, 3, 6 }, new int[] { } });
        CheckIntervals(Intervals.UnorderedNoOverlaps(Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("porridge"), Intervals.Term("hot")), Intervals.Term("porridge")), "field1", 3, new int[][] { new int[] { }, new[] { 1, 4, 2, 7, 4, 17 }, new[] { 1, 5, 4, 7 }, new int[] { }, new[] { 1, 4, 2, 7, 4, 17 }, new int[] { } });
        CheckIntervals(Intervals.UnorderedNoOverlaps(Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("porridge"), Intervals.Term("hot")), Intervals.Term("porridge")), "field2", 1, new int[][] { new int[] { }, new int[] { }, new int[] { }, new int[] { }, new[] { 0, 3 }, new int[] { } });
        IntervalsSource source = Intervals.UnorderedNoOverlaps(Intervals.Term("porridge"), Intervals.Unordered(Intervals.Term("pease"), Intervals.Term("porridge")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 1, 4, 4, 7 }, new[] { 1, 4, 4, 7 }, new int[] { }, new[] { 1, 4, 4, 7 }, new int[] { } });
        // automatic rewrites mean that we end up with 11 sources to visit
        CheckVisits(source, 11, "porridge", "pease");
    }

    public virtual void TestContainedBy()
    {
        IntervalsSource source = Intervals.ContainedBy(Intervals.Term("porridge"), Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("cold")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 4, 4, 7, 7 }, new[] { 1, 1, 7, 7 }, new int[] { }, new[] { 4, 4 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 4, 4, 26, 34);
        MatchesIterator subs = mi.GetSubMatches();
        AssertMatch(subs, 4, 4, 26, 34);
        AssertFalse(subs.Next());
        AssertMatch(mi, 7, 7, 47, 55);
        subs = mi.GetSubMatches();
        AssertMatch(subs, 7, 7, 47, 55);
        AssertFalse(subs.Next());
        AssertFalse(mi.Next());
        AssertEquals(1, source.MinExtent());
        CheckVisits(source, 5, "porridge", "pease", "cold");
    }

    public virtual void TestContaining()
    {
        IntervalsSource source = Intervals.Containing(Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("cold")), Intervals.Term("porridge"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 3, 5, 6, 21 }, new[] { 0, 2, 6, 17 }, new int[] { }, new[] { 3, 5 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 3, 5, 20, 39);
        MatchesIterator subs = mi.GetSubMatches();
        AssertMatch(subs, 3, 3, 20, 25);
        AssertMatch(subs, 4, 4, 26, 34);
        AssertMatch(subs, 5, 5, 35, 39);
        AssertFalse(subs.Next());
        AssertMatch(mi, 6, 21, 41, 118);
        subs = mi.GetSubMatches();
        AssertMatch(subs, 6, 6, 41, 46);
        AssertMatch(subs, 7, 7, 47, 55);
        AssertMatch(subs, 21, 21, 114, 118);
        AssertFalse(subs.Next());
        AssertFalse(mi.Next());
        AssertEquals(2, source.MinExtent());
    }

    public virtual void TestNotContaining()
    {
        IntervalsSource source = Intervals.NotContaining(Intervals.Ordered(Intervals.Term("porridge"), Intervals.Term("pease")), Intervals.Term("hot"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 4, 6 }, new[] { 1, 3 }, new int[] { }, new[] { 4, 6 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 4, 6, 26, 46);
        MatchesIterator subs = mi.GetSubMatches();
        AssertMatch(subs, 4, 4, 26, 34);
        AssertMatch(subs, 6, 6, 41, 46);
        AssertFalse(subs.Next());
        AssertFalse(mi.Next());
        AssertEquals(2, source.MinExtent());
    }

    public virtual void TestMaxGaps()
    {
        IntervalsSource source = Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w3"), Intervals.Term("w4")));
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new[] { 0, 3, 2, 4, 3, 6 } });
        MatchesIterator mi = GetMatches(source, 5, "field2");
        AssertMatch(mi, 0, 3, 0, 11);
        AssertEquals(3, source.MinExtent());
        AssertEquals(source, source);
        AssertEquals(source, Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w3"), Intervals.Term("w4"))));
        AssertNotEquals(source, Intervals.Maxgaps(2, Intervals.Unordered(Intervals.Term("w1"), Intervals.Term("w3"), Intervals.Term("w4"))));
    }

    public virtual void TestMaxGapsWithRepeats()
    {
        IntervalsSource source = Intervals.Maxgaps(11, Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("pease"), Intervals.Term("hot")));
        CheckIntervals(source, "field1", 1, new int[][] { new int[] { }, new int[] { }, new[] { 0, 5 }, new int[] { }, new int[] { }, new int[] { } });
        AssertGaps(source, 2, "field1", new int[] { 3 });
    }

    public virtual void TestMaxGapsWithOnlyRepeats()
    {
        IntervalsSource source = Intervals.Maxgaps(1, Intervals.Ordered(Intervals.Or(Intervals.Term("pease"), Intervals.Term("hot")), Intervals.Or(Intervals.Term("pease"), Intervals.Term("hot"))));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 2, 2, 3 }, new[] { 3, 5, 5, 6 }, new int[] { }, new[] { 0, 2, 2, 3 }, new int[] { } });
        AssertGaps(source, 1, "field1", new int[] { 1, 0 });
    }

    public virtual void TestNestedMaxGaps()
    {
        IntervalsSource source = Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Ordered(Intervals.Term("w1"), Intervals.Term("w3")), Intervals.Term("w4")));
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new[] { 0, 3, 3, 6, 4, 8 } });
        AssertGaps(source, 5, "field2", new int[] { 0, 0, 1 });
        MatchesIterator mi = GetMatches(source, 5, "field2");
        AssertMatch(mi, 0, 3, 0, 11);
        AssertMatch(mi, 3, 6, 9, 20);
        AssertMatch(mi, 4, 8, 12, 26);
        AssertEquals(3, source.MinExtent());
    }

    public virtual void TestMinimumShouldMatch()
    {
        IntervalsSource source = Intervals.AtLeast(3, Intervals.Term("porridge"), Intervals.Term("hot"), Intervals.Term("twelve"), Intervals.Term("nine"), Intervals.Term("pease"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 2, 1, 3, 2, 4, 6, 11, 7, 17 }, new[] { 3, 5, 4, 6, 5, 7, 6, 11, 7, 21 }, new int[] { }, new[] { 0, 2, 1, 3, 2, 4, 6, 11, 7, 17, 11, 21 }, new int[] { } });
        AssertGaps(source, 1, "field1", new int[] { 0, 0, 0, 3, 8 });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 0, 2, 0, 18);
        MatchesIterator subs = mi.GetSubMatches();
        AssertNotNull(subs);
        AssertMatch(subs, 0, 0, 0, 5);
        AssertMatch(subs, 1, 1, 6, 14);
        AssertMatch(subs, 2, 2, 15, 18);
        AssertFalse(subs.Next());
        AssertTrue(mi.Next());
        AssertTrue(mi.Next());
        AssertMatch(mi, 6, 11, 41, 71);
        subs = mi.GetSubMatches();
        AssertMatch(subs, 6, 6, 41, 46);
        AssertMatch(subs, 7, 7, 47, 55);
        AssertMatch(subs, 11, 11, 67, 71);
        AssertEquals(3, source.MinExtent());
    }

    public virtual void TestMinShouldMatch2()
    {
        IntervalsSource source = Intervals.AtLeast(2, Intervals.Unordered(Intervals.Term("alph"), Intervals.Term("ran")), Intervals.Term("where"), Intervals.Term("river"));
        MatchesIterator mi = GetMatches(source, 1, "field2");
        // contains "where" and "river"
        AssertMatch(mi, 0, 4, 0, 27);
        MatchesIterator subs = mi.GetSubMatches();
        AssertNotNull(subs);
        AssertMatch(subs, 0, 0, 0, 5);
        AssertMatch(subs, 4, 4, 22, 27);
        AssertFalse(subs.Next());
        // contains "river" and unordered("alph", "run")
        AssertMatch(mi, 1, 5, 6, 31);
        subs = mi.GetSubMatches();
        AssertNotNull(subs);
        AssertMatch(subs, 1, 1, 6, 10);
        AssertMatch(subs, 4, 4, 22, 27);
        AssertMatch(subs, 5, 5, 28, 31);
        AssertFalse(subs.Next());
        AssertFalse(mi.Next());
    }

    public virtual void TestDegenerateMinShouldMatch()
    {
        IntervalsSource source = Intervals.Ordered(Intervals.AtLeast(1, Intervals.Term("interest")), Intervals.AtLeast(1, Intervals.Term("anyone")));
        MatchesIterator mi = GetMatches(source, 0, "field1");
        AssertMatch(mi, 2, 4, 11, 29);
        MatchesIterator subs = mi.GetSubMatches();
        AssertNotNull(subs);
        AssertMatch(subs, 2, 2, 11, 19);
        AssertMatch(subs, 4, 4, 23, 29);
        AssertFalse(subs.Next());
        AssertFalse(mi.Next());
    }

    public virtual void TestNoMatchMinShouldMatch()
    {
        IntervalsSource source = Intervals.AtLeast(4, Intervals.Term("a"), Intervals.Term("b"));
        CheckIntervals(source, "field", 0, new int[][] { });
    }

    public virtual void TestDefinedGaps()
    {
        IntervalsSource source = Intervals.Phrase(Intervals.Term("pease"), Intervals.Extend(Intervals.Term("cold"), 1, 1), Intervals.Term("porridge"));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 3, 7 }, new[] { 0, 4 }, new int[] { }, new[] { 3, 7 }, new int[] { } });
        AssertEquals(5, source.MinExtent());
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 3, 7, -1, -1);
        MatchesIterator sub = mi.GetSubMatches();
        AssertNotNull(sub);
        AssertMatch(sub, 3, 3, 20, 25);
        AssertMatch(sub, 4, 6, -1, -1);
        AssertMatch(sub, 7, 7, 47, 55);
        source = Intervals.Extend(Intervals.Term("w1"), 5, int.MaxValue);
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new[] { 0, int.MaxValue - 1, 0, int.MaxValue - 1, 5, int.MaxValue - 1 } });
        AssertEquals(int.MaxValue, source.MinExtent());
    }

    public virtual void TestAfter()
    {
        IntervalsSource source = Intervals.After(Intervals.Term("porridge"), Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("cold")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 7, 7 }, new[] { 4, 4, 7, 7 }, new int[] { }, new[] { 7, 7 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertMatch(mi, 7, 7, 47, 55);
        MatchesIterator sub = mi.GetSubMatches();
        AssertNotNull(sub);
        AssertMatch(sub, 7, 7, 47, 55);
        AssertFalse(sub.Next());
        AssertEquals(1, source.MinExtent());
    }

    public virtual void TestBefore()
    {
        IntervalsSource source = Intervals.Before(Intervals.Term("cold"), Intervals.Term("twelve"));
        CheckIntervals(source, "field1", 2, new int[][] { new int[] { }, new int[] { }, new[] { 2, 2 }, new int[] { }, new[] { 5, 5 }, new int[] { } });
        AssertEquals(1, source.MinExtent());
    }

    public virtual void TestWithin()
    {
        IntervalsSource source = Intervals.Within(Intervals.Term("hot"), 6, Intervals.Or(Intervals.Term("porridge"), Intervals.Term("fraggle")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 2, 2 }, new[] { 5, 5, 21, 21 }, new int[] { }, new[] { 2, 2 }, new int[] { } });
        AssertEquals(1, source.MinExtent());
    }

    public virtual void TestOverlapping()
    {
        IntervalsSource source = Intervals.Overlapping(Intervals.Unordered(Intervals.Term("hot"), Intervals.Term("porridge")), Intervals.Unordered(Intervals.Term("cold"), Intervals.Term("pease")));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 2, 4, 7, 17 }, new[] { 5, 7, 7, 21 }, new int[] { }, new[] { 2, 4 }, new int[] { } });
        AssertGaps(source, 2, "field1", new int[] { 1, 13 });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 2, 4, 15, 34);
        MatchesIterator sub = mi.GetSubMatches();
        AssertNotNull(sub);
        AssertMatch(sub, 2, 2, 15, 18);
        AssertMatch(sub, 4, 4, 26, 34);
        AssertFalse(sub.Next());
        AssertMatch(mi, 7, 17, 47, 99);
        AssertEquals(2, source.MinExtent());
    }

    public virtual void TestFixedField()
    {
        IntervalsSource source = Intervals.Phrase(Intervals.Term("alph"), Intervals.FixField("field1", Intervals.Term("hot")));
        // We search in field2, but 'hot' will report intervals from field1
        CheckIntervals(source, "field2", 1, new int[][] { new int[] { }, new[] { 1, 2 }, new int[] { }, new int[] { }, new int[] { }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 1, "field2");
        AssertNotNull(mi);
        AssertMatch(mi, 1, 2, 6, 18);
    }

    public virtual void TestPrefix()
    {
        IntervalsSource source = Intervals.Prefix(new BytesRef("p"));
        CheckIntervals(source, "field1", 5, new int[][] { new int[] { }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7, 10, 10, 27, 27 }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7, 10, 10 }, new[] { 7, 7 }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7, 10, 10 }, new[] { 0, 0 } });
        MatchesIterator mi = GetMatches(source, 1, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 0, 0, 0, 5);
        AssertMatch(mi, 1, 1, 6, 14);
        IntervalsSource noSuch = Intervals.Prefix(new BytesRef("qqq"));
        CheckIntervals(noSuch, "field1", 0, new int[][] { });
        IntervalsSource s = Intervals.Prefix(new BytesRef("p"), 1);
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [p*] expanded to too many terms (limit 1)", e.GetMessage());
        // doc 1 contains the terms "pease", "porridge" and "pot"
        e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), () => GetMatches(s, 1, "field1"));
        AssertEquals("Automaton [p*] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(Intervals.Prefix(new BytesRef("p")), 1);
    }

    public virtual void TestWildcard()
    {
        IntervalsSource source = Intervals.Wildcard(new BytesRef("?ot"));
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 2, 2, 10, 10, 17, 17, 27, 27 }, new[] { 5, 5, 10, 10, 21, 21 }, new[] { 3, 3 }, new[] { 2, 2, 10, 10, 17, 17 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 4, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 2, 2, 15, 18);
        AssertMatch(mi, 10, 10, 63, 66);
        AssertMatch(mi, 17, 17, 97, 100);
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            IntervalsSource s = Intervals.Wildcard(new BytesRef("?ot"), 1);
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [?ot] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(Intervals.Wildcard(new BytesRef("p??")), 1);
    }

    public virtual void TestRegexp()
    {
        IntervalsSource source = Intervals.Regexp(new BytesRef(".ot"));
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 2, 2, 10, 10, 17, 17, 27, 27 }, new[] { 5, 5, 10, 10, 21, 21 }, new[] { 3, 3 }, new[] { 2, 2, 10, 10, 17, 17 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 4, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 2, 2, 15, 18);
        AssertMatch(mi, 10, 10, 63, 66);
        AssertMatch(mi, 17, 17, 97, 100);
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            IntervalsSource s = Intervals.Regexp(new BytesRef(".ot"), 1);
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [.ot] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(Intervals.Regexp(new BytesRef("p.*")), 1);
    }

    public virtual void TestFuzzyTerm()
    {
        // matches 'pot'
        IntervalsSource source = Intervals.FuzzyTerm("kot", 1);
        CheckIntervals(source, "field1", 4, new int[][] { new int[] { }, new[] { 2, 2, 10, 10, 17, 17, 27, 27 }, new[] { 5, 5, 10, 10, 21, 21 }, new[] { 3, 3 }, new[] { 2, 2, 10, 10, 17, 17 }, new int[] { } });
        MatchesIterator mi = GetMatches(source, 4, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 2, 2, 15, 18);
        AssertMatch(mi, 10, 10, 63, 66);
        AssertMatch(mi, 17, 17, 97, 100);
        // Check limits.
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            IntervalsSource s = Intervals.FuzzyTerm("kot", 1, FuzzyQuery.defaultPrefixLength, FuzzyQuery.defaultTranspositions, 1);
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [kot~1] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(Intervals.FuzzyTerm("kot", FuzzyQuery.defaultMaxEdits), 1);
    }

    public virtual void TestRange()
    {
        IntervalsSource source = Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true);
        CheckIntervals(source, "field1", 6, new int[][] { new[] { 5, 5 }, new[] { 2, 2, 5, 5, 12, 12, 17, 17, 21, 21, 29, 29 }, new[] { 2, 2, 5, 5, 12, 12, 17, 17, 21, 21, 27, 27 }, new[] { 1, 1, 3, 3, 4, 4 }, new[] { 2, 2, 5, 5, 17, 17 }, new[] { 2, 2 } });
        MatchesIterator mi = GetMatches(source, 3, "field1");
        AssertNotNull(mi);
        AssertMatch(mi, 1, 1, 4, 8);
        AssertMatch(mi, 3, 3, 15, 18);
        AssertMatch(mi, 4, 4, 19, 24);
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            IntervalsSource s = Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true, 1);
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [{cold,hot}] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(source, 1);
    }

    public virtual void TestOpenEndedRange()
    {
        {
            IntervalsSource source = Intervals.Range(new BytesRef("porridge"), null, false, false);
            CheckIntervals(source, "field1", 5, new int[][] { new int[] { 3, 3 }, new int[] { 9, 9, 10, 10, 14, 14, 18, 18, 22, 22, 26, 26, 27, 27 }, new int[] { 9, 9, 10, 10, 11, 11, 14, 14, 18, 18, 22, 22, 26, 26 }, new int[] { 8, 8 }, new int[] { 9, 9, 10, 10, 12, 12, 14, 14, 18, 18, 21, 21 }, new int[] { } });
            MatchesIterator mi = GetMatches(source, 3, "field1");
            AssertNotNull(mi);
            AssertMatch(mi, 8, 8, 37, 41);
        }

        {
            IntervalsSource source = Intervals.Range(null, new BytesRef("anyone"), false, true);
            CheckIntervals(source, "field1", 1, new int[][] { new int[] { 4, 4 }, new int[] { }, new int[] { }, new int[] { }, new int[] { }, new int[] { } });
            MatchesIterator mi = GetMatches(source, 0, "field1");
            AssertNotNull(mi);
            AssertMatch(mi, 4, 4, 23, 29);
        }
    }

    public virtual void TestWrappedFilters()
    {
        IntervalsSource source = Intervals.Or(Intervals.Term("nine"), Intervals.Maxgaps(1, Intervals.Or(Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("hot")), Intervals.Ordered(Intervals.Term("pease"), Intervals.Term("cold")))));
        CheckIntervals(source, "field1", 3, new int[][] { new int[] { }, new[] { 0, 2, 3, 5, 11, 11, 28, 28 }, new[] { 0, 2, 3, 5 }, new int[] { }, new[] { 0, 2, 3, 5, 11, 11 }, new int[] { } });
    }

    public virtual void TestMultiTerm()
    {
        RegExp re = new RegExp("p.*e");
        Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(re.ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        IntervalsSource source = Intervals.Multiterm(new CompiledAutomaton(automaton), re.ToString());
        CheckIntervals(source, "field1", 5, new int[][] { new int[] { }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7 }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7 }, new[] { 7, 7 }, new[] { 0, 0, 1, 1, 3, 3, 4, 4, 6, 6, 7, 7 }, new[] { 0, 0 } });
        IndexSearcher.TooManyClauses e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            IntervalsSource s = Intervals.Multiterm(new CompiledAutomaton(automaton), 1, re.ToString());
            foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
            {
                s.Intervals("field1", ctx);
            }
        }));
        AssertEquals("Automaton [p(.)*e] expanded to too many terms (limit 1)", e.GetMessage());
        CheckVisits(source, 1);
    }

    // basic test for equality and inequality of instances created by the factories
    public virtual void TestEquality()
    {
        AssertEquals(Intervals.Term("wibble"), Intervals.Term("wibble"));
        AssertEquals(Intervals.Prefix(new BytesRef("p"), 1), Intervals.Prefix(new BytesRef("p"), 1));
        AssertEquals(Intervals.FuzzyTerm("kot", 1), Intervals.FuzzyTerm("kot", 1));
        AssertEquals(Intervals.Regexp(new BytesRef(".*ot")), Intervals.Regexp(new BytesRef(".*ot")));
        AssertEquals(Intervals.Wildcard(new BytesRef("*.txt")), Intervals.Wildcard(new BytesRef("*.txt")));
        AssertEquals(Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true), Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true));
        AssertNotEquals(Intervals.Term("wibble"), Intervals.Term("wobble"));
        AssertNotEquals(Intervals.Prefix(new BytesRef("p"), 1), Intervals.Prefix(new BytesRef("b"), 1));
        AssertNotEquals(Intervals.FuzzyTerm("kot", 1), Intervals.FuzzyTerm("kof", 1));
        AssertNotEquals(Intervals.Regexp(new BytesRef(".*ot")), Intervals.Regexp(new BytesRef(".*at")));
        AssertNotEquals(Intervals.Wildcard(new BytesRef("*.txt")), Intervals.Wildcard(new BytesRef("*.tat")));
        AssertNotEquals(Intervals.Range(new BytesRef("warm"), new BytesRef("hot"), true, true), Intervals.Range(new BytesRef("cold"), new BytesRef("hot"), true, true));
    }
}