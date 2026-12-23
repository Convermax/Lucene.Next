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
    private static readonly string[] VOCAB = { "a", "b", "c", "d", "e", "f", "g", "h", "i" };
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
                    int clauseCount = TestUtil.NextInt(Random(), 2, 3);
                    IList<IList<IntervalsSource>> alternatives = new List<IList<IntervalsSource>>();
                    for (int c = 0; c < clauseCount; c++)
                    {
                        alternatives.Add(RandomAlternatives(c));
                    }

                    // -1 means no gap limit
                    int maxGaps = Random().NextInt(7) - 1;
                    IntervalsSource actual = Combine(ordered, maxGaps, ToDisjunctions(alternatives));
                    IntervalsSource expected = Expand(ordered, maxGaps, alternatives);
                    foreach (LeafReaderContext ctx in reader.Leaves())
                    {
                        AssertEquals((ordered ? "ordered" : "unordered") + " maxGaps=" + maxGaps + " clauses=" + alternatives, MinimalMatches(expected, ctx), MinimalMatches(actual, ctx));
                    }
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
    private static IntervalsSource Expand(bool ordered, int maxGaps, IList<IList<IntervalsSource>> alternatives)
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
            sources.Add(Combine(ordered, maxGaps, clauses));
        }

        return Intervals.Or(false, sources);
    }

    private static IList<IntervalsSource> RandomAlternatives(int clause)
    {
        int count = TestUtil.NextInt(Random(), 1, 3);
        IList<IntervalsSource> alts = new List<IntervalsSource>();
        for (int i = 0; i < count; i++)
        {
            alts.Add(RandomAlternative(clause));
        }

        return alts;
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
