using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lucene.Queries.Intervals;

/// <summary>
/// Checks that combining fixed-width disjunction alternatives into a single source gives the same
/// minimal matches as fully expanding the cross product of all alternatives
/// </summary>
public class TestRandomDisjunctionEquivalence : LuceneTestCase
{
    private const string FIELD = "f";
    private static readonly string[] VOCAB = { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l" };
    private const int TERMS_PER_CLAUSE = 3;

    // Each clause draws from its own terms: if clauses can match the same term, the expanded form
    // deduplicates identical sources and so is not comparable
    public virtual void TestGroupedMatchesFullyExpanded()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            IndexRandomDocs(dir);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                int iters = AtLeast(300);
                for (int i = 0; i < iters; i++)
                {
                    bool ordered = Random().NextBoolean();
                    int clauseCount = TestUtil.NextInt(Random(), 2, 4);
                    // optionally make one clause variable width: under maxgaps, its inner gaps then count
                    // as width, so the grouped alternatives next to it must be split
                    int variableClause = Random().NextBoolean() ? Random().NextInt(clauseCount) : -1;
                    IList<IList<IntervalsSource>> alternatives = new List<IList<IntervalsSource>>();
                    for (int c = 0; c < clauseCount; c++)
                    {
                        if (c == variableClause)
                        {
                            IList<IntervalsSource> alts = RandomAlternatives(c, 1);
                            alts.Add(RandomVariableWidthAlternative(c));
                            alternatives.Add(alts);
                        }
                        else
                        {
                            // with a variable-width clause, make sure there is something to group
                            alternatives.Add(RandomAlternatives(c, variableClause >= 0 ? 2 : 1));
                        }
                    }

                    // -1 means no gap limit
                    int maxGaps = Random().NextInt(7) - 1;
                    Func<IntervalsSource, IntervalsSource> wrapper = RandomWrapper();
                    IntervalsSource actual = wrapper(Combine(ordered, maxGaps, ToDisjunctions(alternatives)));
                    IntervalsSource expected = Expand(ordered, maxGaps, alternatives, wrapper);
                    foreach (LeafReaderContext ctx in reader.Leaves())
                    {
                        AssertEquals(actual + " maxGaps=" + maxGaps + " clauses=" + alternatives, MinimalMatches(expected, ctx), MinimalMatches(actual, ctx));
                    }
                }
            }
        }
    }

    // Grouping single-term alternatives next to a variable-width clause under maxgaps hides the only
    // match: the grouped form minimizes to b[2] + "e f"[6,7] + c[8], which has 3 gaps, while the
    // expanded a-branch keeps a[0] + "e x x f"[1,5] + c[8], which has 2
    public virtual void TestGroupedTermsNextToVariableWidthClauseUnderMaxGaps()
    {
        IntervalsSource ef = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
        AssertSameMatchesAsExpanded("a e b x x f e f c", false, 2, new List<IList<IntervalsSource>> { new List<IntervalsSource> { Intervals.Term("a"), Intervals.Term("b") }, new List<IntervalsSource> { Intervals.Term("c") }, new List<IntervalsSource> { ef } });
    }

    // As above, with phrases of the same length as the grouped alternatives
    public virtual void TestGroupedPhrasesNextToVariableWidthClauseUnderMaxGaps()
    {
        IntervalsSource ef = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
        AssertSameMatchesAsExpanded("a a e b b x x f e f c", false, 2, new List<IList<IntervalsSource>> { new List<IntervalsSource> { Intervals.Phrase("a", "a"), Intervals.Phrase("b", "b") }, new List<IntervalsSource> { Intervals.Term("c") }, new List<IntervalsSource> { ef } });
    }

    // The grouped alternatives sit inside a variable-width clause: minimizing that clause keeps
    // only b[5] + c[6], which leaves 2 gaps to "e f"[1,2], while the expanded a-branch
    // a[0] + c[6] encloses "e f" and leaves none
    public virtual void TestGroupedTermsNestedInVariableWidthClauseUnderMaxGaps()
    {
        IntervalsSource ef = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
        IntervalsSource grouped = Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Ordered(Intervals.Or(Intervals.Term("a"), Intervals.Term("b")), Intervals.Term("c")), ef));
        IntervalsSource expanded = Intervals.Or(false, Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Ordered(Intervals.Term("a"), Intervals.Term("c")), ef)), Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Ordered(Intervals.Term("b"), Intervals.Term("c")), ef)));
        AssertSameMatches("a e f x x b c", grouped, expanded);
    }

    // Grouping the alternatives in the middle of a variable-width clause and a following clause
    // only finds the chain through the first of them, which has too many gaps, where choosing the c
    // and the second e..f leaves exactly three
    public virtual void TestGroupedAlternativesBeforeVariableWidthClauseUnderMaxGaps()
    {
        IntervalsSource ef = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
        AssertSameMatchesAsExpanded("a b e f c e x x x f d", true, 3, new List<IList<IntervalsSource>> { new List<IntervalsSource> { Intervals.Term("a") }, new List<IntervalsSource> { Intervals.Term("b"), Intervals.Term("c") }, new List<IntervalsSource> { ef }, new List<IntervalsSource> { Intervals.Term("d") } });
    }

    // The interval a..c contains x, so x must not be returned, even though b..c is not there
    public virtual void TestNotContainedByIsExcludedByEveryAlternative()
    {
        IntervalsSource big = Intervals.Ordered(Intervals.Or(Intervals.Term("a"), Intervals.Term("b")), Intervals.Term("c"));
        AssertTrue(MatchesIn("a x c", Intervals.NotContainedBy(Intervals.Term("x"), big)).Count == 0);
        // only a..c and b..c contain an x, and the b..c interval hides a..c if they are not separate
        AssertEquals(new SortedSet<string>(StringComparer.Ordinal) { "0:0-0" }, MatchesIn("x a x b c", Intervals.NotContainedBy(Intervals.Term("x"), big)));
    }

    // maxwidth does not stop the gap limit from reaching the source it wraps: the interval [0,8] has
    // 2 gaps and is 9 wide, but minimizing to [2,8] without the limit hides it
    public virtual void TestMaxWidthPassesGapLimitThrough()
    {
        IntervalsSource q = Intervals.Ordered(Intervals.Term("a"), Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f")), Intervals.Term("c"));
        string text = "a e a x x f e f c";
        AssertEquals(new SortedSet<string>(StringComparer.Ordinal) { "0:0-8" }, MatchesIn(text, Intervals.Maxgaps(2, q)));
        AssertEquals(new SortedSet<string>(StringComparer.Ordinal) { "0:0-8" }, MatchesIn(text, Intervals.Maxgaps(2, Intervals.Maxwidth(9, q))));
    }

    private static ISet<string> MatchesIn(string text, IntervalsSource source)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text, Field.Store.NO));
                writer.AddDocument(doc);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                return MinimalMatches(source, reader.Leaves()[0]);
            }
        }
    }

    private static void AssertSameMatchesAsExpanded(string text, bool ordered, int maxGaps, IList<IList<IntervalsSource>> alternatives)
    {
        AssertSameMatches(text, Combine(ordered, maxGaps, ToDisjunctions(alternatives)), Expand(ordered, maxGaps, alternatives, (s) => s));
    }

    private static void AssertSameMatches(string text, IntervalsSource actual, IntervalsSource expected)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text, Field.Store.NO));
                writer.AddDocument(doc);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                ISet<string> expectedMatches = MinimalMatches(expected, ctx);
                AssertFalse("expected a match for " + expected, expectedMatches.Count == 0);
                AssertEquals(actual.ToString(), expectedMatches, MinimalMatches(actual, ctx));
            }
        }
    }

    // The gap limit has to be applied before minimization. Here the narrowest candidate that ends at
    // the last i is too gappy, but a wider one that uses a different e..f interval is not
    public virtual void TestGapLimitIsAppliedBeforeMinimization()
    {
        string text = "c i i c c e b x x x f e f i x c e i";
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text, Field.Store.NO));
                writer.AddDocument(doc);
            }

            IntervalsSource first = Intervals.Prefix(new BytesRef("c"));
            IntervalsSource second = Intervals.Maxgaps(0, Intervals.Term("b"));
            IntervalsSource variable = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
            IntervalsSource last = Intervals.Term("i");
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (bool ordered in new bool[] { true, false })
                {
                    IntervalsSource actual = Combine(ordered, 2, new List<IntervalsSource> { Intervals.Or(first, second), variable, last });
                    IntervalsSource expected = Intervals.Or(false, Combine(ordered, 2, new List<IntervalsSource> { first, variable, last }), Combine(ordered, 2, new List<IntervalsSource> { second, variable, last }));
                    LeafReaderContext ctx = reader.Leaves()[0];
                    ISet<string> expectedMatches = MinimalMatches(expected, ctx);
                    AssertTrue(expectedMatches.ToString(), expectedMatches.Contains(ordered ? "0:4-13" : "0:5-13"));
                    AssertEquals(expectedMatches, MinimalMatches(actual, ctx));
                }
            }
        }
    }

    // Grouping alternatives is only safe if what wraps them cannot be confused by a narrower match
    // hiding a wider one. In this document the narrowest match of the grouped alternatives does not
    // contain the x..x interval, but the wider match of the b alternative does.
    public virtual void TestWrapperSeesAlternativesInFull()
    {
        string text = "b x c e x f i f";
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text, Field.Store.NO));
                writer.AddDocument(doc);
            }

            IntervalsSource first = Intervals.Prefix(new BytesRef("c"));
            IntervalsSource second = Intervals.Term("b");
            IntervalsSource variable = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
            IntervalsSource last = Intervals.Term("i");
            IntervalsSource small = Intervals.Ordered(Intervals.Term("x"), Intervals.Term("x"));
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (bool ordered in new bool[] { true, false })
                {
                    foreach (int maxGaps in new int[] { -1, 2 })
                    {
                        Func<IntervalsSource, IntervalsSource> wrapper = (s) => Intervals.Containing(s, small);
                        IntervalsSource actual = wrapper(Combine(ordered, maxGaps, new List<IntervalsSource> { Intervals.Or(first, second), variable, last }));
                        IntervalsSource expected = Intervals.Or(false, wrapper(Combine(ordered, maxGaps, new List<IntervalsSource> { first, variable, last })), wrapper(Combine(ordered, maxGaps, new List<IntervalsSource> { second, variable, last })));
                        LeafReaderContext ctx = reader.Leaves()[0];
                        ISet<string> expectedMatches = MinimalMatches(expected, ctx);
                        AssertTrue(expectedMatches.ToString(), expectedMatches.Contains("0:0-6"));
                        AssertEquals(expectedMatches, MinimalMatches(actual, ctx));
                    }
                }
            }
        }
    }

    // A gap limit around a wrapper has to reach the source it wraps. Here
    // the narrowest match of the grouped alternatives has too many gaps, but a wider one does not
    public virtual void TestGapLimitIsPassedThroughWrappers()
    {
        string text = "i f i x b c x b e c i x f e f i f f i";
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text, Field.Store.NO));
                writer.AddDocument(doc);
            }

            IntervalsSource first = Intervals.Prefix(new BytesRef("c"));
            IntervalsSource second = Intervals.Maxgaps(0, Intervals.Term("b"));
            IntervalsSource variable = Intervals.Ordered(Intervals.Term("e"), Intervals.Term("f"));
            IntervalsSource last = Intervals.Term("i");
            IList<Func<IntervalsSource, IntervalsSource>> wrappers = new List<Func<IntervalsSource, IntervalsSource>> { (s) => Intervals.FixField(FIELD, s), (s) => Intervals.Extend(s, 0, 1), (s) => Intervals.Maxwidth(20, s), (s) => Intervals.Maxgaps(5, s) };
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (Func<IntervalsSource, IntervalsSource> wrapper in wrappers)
                {
                    IntervalsSource actual = Intervals.Maxgaps(2, wrapper(Combine(true, -1, new List<IntervalsSource> { Intervals.Or(first, second), variable, last })));
                    IntervalsSource expected = Intervals.Or(false, Intervals.Maxgaps(2, wrapper(Combine(true, -1, new List<IntervalsSource> { first, variable, last }))), Intervals.Maxgaps(2, wrapper(Combine(true, -1, new List<IntervalsSource> { second, variable, last }))));
                    LeafReaderContext ctx = reader.Leaves()[0];
                    ISet<string> expectedMatches = MinimalMatches(expected, ctx);
                    AssertFalse(expected.ToString(), expectedMatches.Count == 0);
                    AssertEquals(actual.ToString(), expectedMatches, MinimalMatches(actual, ctx));
                }
            }
        }
    }

    private static IList<IntervalsSource> ToDisjunctions(IList<IList<IntervalsSource>> alternatives)
    {
        IList<IntervalsSource> disjunctions = new List<IntervalsSource>();
        foreach (IList<IntervalsSource> alts in alternatives)
        {
            disjunctions.Add(Intervals.Or(alts));
        }

        return disjunctions;
    }

    private static IntervalsSource Combine(bool ordered, int maxGaps, IList<IntervalsSource> clauses)
    {
        IntervalsSource[] array = clauses.ToArray();
        IntervalsSource combined = ordered ? Intervals.Ordered(array) : Intervals.Unordered(array);
        return maxGaps < 0 ? combined : Intervals.Maxgaps(maxGaps, combined);
    }

    // Reference: one source per element of the cross product of the alternatives, with no grouping
    private static IntervalsSource Expand(bool ordered, int maxGaps, IList<IList<IntervalsSource>> alternatives, Func<IntervalsSource, IntervalsSource> wrapper)
    {
        IList<IList<IntervalsSource>> product = new List<IList<IntervalsSource>>();
        product.Add(new List<IntervalsSource>());
        foreach (IList<IntervalsSource> alts in alternatives)
        {
            IList<IList<IntervalsSource>> next = new List<IList<IntervalsSource>>();
            foreach (IList<IntervalsSource> prefix in product)
            {
                foreach (IntervalsSource alt in alts)
                {
                    IList<IntervalsSource> extended = new List<IntervalsSource>(prefix);
                    extended.Add(alt);
                    next.Add(extended);
                }
            }

            product = next;
        }

        IList<IntervalsSource> sources = new List<IntervalsSource>();
        foreach (IList<IntervalsSource> clauses in product)
        {
            sources.Add(wrapper(Combine(ordered, maxGaps, clauses)));
        }

        return Intervals.Or(false, sources);
    }

    // Wraps the source in something that can be sensitive to the width of the source
    private static Func<IntervalsSource, IntervalsSource> RandomWrapper()
    {
        IntervalsSource other = Random().NextBoolean() ? Intervals.Term(VOCAB[Random().NextInt(VOCAB.Length)]) : Intervals.Ordered(Intervals.Term(VOCAB[Random().NextInt(VOCAB.Length)]), Intervals.Term(VOCAB[Random().NextInt(VOCAB.Length)]));
        // chosen here so that every source the wrapper is applied to gets the same one
        int amount = Random().NextInt(4);
        switch (Random().NextInt(13))
        {
            case 0:
                return (s) => Intervals.Containing(s, other);
            case 1:
                return (s) => Intervals.ContainedBy(s, other);
            case 2:
                return (s) => Intervals.Overlapping(s, other);
            case 3:
                return (s) => Intervals.NotContaining(s, other);
            case 4:
                return (s) => Intervals.NotContainedBy(s, other);
            case 5:
                return (s) => Intervals.NonOverlapping(s, other);
            case 6:
                return (s) => Intervals.Extend(s, 0, amount);
            case 7:
                return (s) => Intervals.FixField(FIELD, s);
            case 8:
                return (s) => Intervals.Phrase(other, s);
            case 9:
                return (s) => Intervals.Ordered(s, other);
            case 10:
                return (s) => Intervals.Unordered(s, other);
            case 11:
                return (s) => Intervals.Maxgaps(amount, s);
            default:
                return (s) => s;
        }
    }

    private static IList<IntervalsSource> RandomAlternatives(int clause, int minCount)
    {
        int count = TestUtil.NextInt(Random(), minCount, 3);
        IList<IntervalsSource> alts = new List<IntervalsSource>();
        for (int i = 0; i < count; i++)
        {
            alts.Add(RandomAlternative(clause));
        }

        return alts;
    }

    // Two distinct terms of the clause, with gaps allowed between them
    private static IntervalsSource RandomVariableWidthAlternative(int clause)
    {
        int first = Random().NextInt(TERMS_PER_CLAUSE);
        int second = (first + 1 + Random().NextInt(TERMS_PER_CLAUSE - 1)) % TERMS_PER_CLAUSE;
        IntervalsSource a = Intervals.Term(VOCAB[clause * TERMS_PER_CLAUSE + first]);
        IntervalsSource b = Intervals.Term(VOCAB[clause * TERMS_PER_CLAUSE + second]);
        return Random().NextBoolean() ? Intervals.Ordered(a, b) : Intervals.Unordered(a, b);
    }

    private static IntervalsSource RandomAlternative(int clause)
    {
        int length = TestUtil.NextInt(Random(), 1, 3);
        string[] terms = new string[length];
        for (int i = 0; i < length; i++)
        {
            terms[i] = VOCAB[clause * TERMS_PER_CLAUSE + Random().NextInt(TERMS_PER_CLAUSE)];
        }

        IntervalsSource source = length == 1 ? Intervals.Term(terms[0]) : Intervals.Phrase(terms);
        switch (Random().NextInt(9))
        {
            case 0:
                return Intervals.Maxgaps(0, source);
            case 1:
                return Intervals.Containing(source, Intervals.Term(terms[0]));
            case 2:
                return Intervals.Extend(source, Random().NextInt(2), Random().NextInt(3));
            case 3:
                return Intervals.Extend(source, 1, Random().NextInt(2));
            case 4:
                return Intervals.Prefix(new BytesRef(terms[0]));
            default:
                return source;
        }
    }

    // Intervals that do not strictly contain another interval from the same document
    private static ISet<string> MinimalMatches(IntervalsSource source, LeafReaderContext ctx)
    {
        ISet<string> result = new SortedSet<string>(StringComparer.Ordinal);
        IntervalIterator it = source.Intervals(FIELD, ctx);
        if (it == null)
        {
            return result;
        }

        while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            IList<int[]> intervals = new List<int[]>();
            while (it.NextInterval() != IntervalIterator.NO_MORE_INTERVALS)
            {
                intervals.Add(new int[] { it.Start(), it.End() });
            }

            foreach (int[] interval in intervals)
            {
                bool minimal = true;
                foreach (int[] other in intervals)
                {
                    bool contains = interval[0] <= other[0] && other[1] <= interval[1];
                    bool same = interval[0] == other[0] && interval[1] == other[1];
                    if (contains && same == false)
                    {
                        minimal = false;
                        break;
                    }
                }

                if (minimal)
                {
                    result.Add(it.DocID() + ":" + interval[0] + "-" + interval[1]);
                }
            }
        }

        return result;
    }

    private static void IndexRandomDocs(Lucene.Store.Directory dir)
    {
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false))))
        {
            int docs = AtLeast(50);
            for (int d = 0; d < docs; d++)
            {
                StringBuilder text = new StringBuilder();
                int length = TestUtil.NextInt(Random(), 4, 20);
                for (int i = 0; i < length; i++)
                {
                    text.Append(VOCAB[Random().NextInt(VOCAB.Length)]).Append(' ');
                }

                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, text.ToString(), Field.Store.NO));
                writer.AddDocument(doc);
            }
        }
    }
}
