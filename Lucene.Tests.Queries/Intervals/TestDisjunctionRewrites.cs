using static Lucene.Queries.Intervals.Intervals;
using Lucene.Search;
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

namespace Lucene.Queries.Intervals;
public class TestDisjunctionRewrites : LuceneTestCase
{
    public virtual void TestDisjunctionSuffix()
    {
        // BLOCK(a,or(b, BLOCK(b, c))) => or(BLOCK(a, b), BLOCK(a, b, c))
        IntervalsSource actual = Intervals.Phrase(Intervals.Term("a"), Intervals.Or(Intervals.Term("b"), Intervals.Phrase("b", "c")));
        IntervalsSource expected = Intervals.Or(Intervals.Phrase("a", "b"), Intervals.Phrase("a", "b", "c"));
        AssertEquals(expected, actual);
    }

    public virtual void TestPhraseDisjunctionWithDifferentLengthClauses()
    {
        IntervalsSource actual = Intervals.Phrase(Intervals.Term("a"), Intervals.Or(Intervals.Term("b"), Intervals.Phrase(Intervals.Term("b"), Intervals.Term("c"))), Intervals.Term("d"));
        IntervalsSource expected = Intervals.Or(Intervals.Phrase("a", "b", "d"), Intervals.Phrase("a", "b", "c", "d"));
        AssertEquals(expected, actual);
    }

    public virtual void TestPhraseDisjunctionWithNestedDifferentLengthClauses()
    {
        IntervalsSource expected = Intervals.Or(Intervals.Phrase(Intervals.Term("a"), Intervals.Or(Intervals.Term("b"), Intervals.Term("p"), Intervals.Term("q")), Intervals.Term("f"), Intervals.Term("g")), Intervals.Phrase(Intervals.Term("a"), Intervals.Ordered(Intervals.Or(Intervals.Term("b"), Intervals.Term("c")), Intervals.Term("d")), Intervals.Term("f"), Intervals.Term("g")));
        IntervalsSource actual = Intervals.Phrase(Intervals.Term("a"), Intervals.Or(Intervals.Ordered(Intervals.Or(Intervals.Term("b"), Intervals.Term("c")), Intervals.Term("d")), Intervals.Term("b"), Intervals.Term("p"), Intervals.Term("q")), Intervals.Term("f"), Intervals.Term("g"));
        AssertEquals(expected, actual);
    }

    public virtual void TestDisjunctionRewritePreservesFilters()
    {
        // Both alternatives have the same fixed width, so no rewrite is needed
        // BLOCK(a, MAXGAPS/3(OR(BLOCK(a, b), BLOCK(c, d))), c)
        // => BLOCK(a, MAXGAPS/3(OR(BLOCK(a, b), BLOCK(c, d))), c)
        IntervalsSource actual = Intervals.Phrase(Intervals.Term("a"), Intervals.Maxgaps(3, Intervals.Or(Intervals.Phrase("a", "b"), Intervals.Phrase("c", "d"))), Intervals.Term("c"));
        IntervalsSource expected = Intervals.Phrase(Intervals.Term("a"), Intervals.Maxgaps(3, Intervals.Or(Intervals.Phrase("a", "b"), Intervals.Phrase("c", "d"))), Intervals.Term("c"));
        AssertEquals(expected, actual);
    }

    public virtual void TestNestedMaxGaps()
    {
        // MAXGAPS/3(ORDERED(MAXGAPS/4(ORDERED(a, or(b, BLOCK(c, d)))), e)
        // => or(MAXGAPS/3(ORDERED(MAXGAPS/4(ORDERED(a, b)), e)), MAXGAPS/3(ORDERED(MAXGAPS/4(ORDERED(a,
        // BLOCK(c, d))), e)))
        IntervalsSource actual = Maxgaps(3, Ordered(Maxgaps(4, Ordered(Term("a"), Or(Term("b"), Phrase("c", "d")))), Term("e")));
        IntervalsSource expected = Or(Maxgaps(3, Ordered(Maxgaps(4, Ordered(Term("a"), Term("b"))), Term("e"))), Maxgaps(3, Ordered(Maxgaps(4, Ordered(Term("a"), Phrase("c", "d"))), Term("e"))));
        AssertEquals(expected, actual);
    }

    public virtual void TestNestedMaxWidth()
    {
        // maxwidth does not automatically pull up disjunctions at construction time, so we need to
        // check
        // that it does the right thing if wrapped by something that does need exact internal accounting
        // PHRASE(a, MAXWIDTH(4, OR(ORDERED(b, c), ORDERED(d, e))), f)
        // => or(PHRASE(a, MAXWIDTH(4, ORDERED(b, c)), f), PHRASE(a, MAXWIDTH(4, ORDERED(d, e)), f))
        IntervalsSource actual = Phrase(Term("a"), Maxwidth(4, Or(Ordered(Term("b"), Term("c")), Ordered(Term("d"), Term("e")))), Term("f"));
        IntervalsSource expected = Or(Phrase(Term("a"), Maxwidth(4, Ordered(Term("b"), Term("c"))), Term("f")), Phrase(Term("a"), Maxwidth(4, Ordered(Term("d"), Term("e"))), Term("f")));
        AssertEquals(expected, actual);
    }

    public virtual void TestNestedFixField()
    {
        // PHRASE(a, FIXFIELD(field, or(PHRASE(a, b), b)), c)
        // => or(PHRASE(a, FIXFIELD(PHRASE(a, b)), c), PHRASE(a, FIXFIELD(b), c))
        IntervalsSource actual = Phrase(Term("a"), FixField("field", Or(Phrase("a", "b"), Term("b"))), Term("c"));
        IntervalsSource expected = Or(Phrase(Term("a"), FixField("field", Phrase("a", "b")), Term("c")), Phrase(Term("a"), FixField("field", Term("b")), Term("c")));
        AssertEquals(expected, actual);
    }

    public virtual void TestContainedBy()
    {
        // the 'big' interval should not be minimized, the 'small' one should be
        // CONTAINED_BY(or("s", BLOCK("s", "t")), MAXGAPS/4(or(ORDERED("a", "b"), ORDERED("c", "d"))))
        // => or(CONTAINED_BY(or("s", BLOCK("s", "t")), MAXGAPS/4(ORDERED("a", "b"))),
        //       CONTAINED_BY(or("s", BLOCK("s", "t")), MAXGAPS/4(ORDERED("c", "d"))))
        IntervalsSource actual = ContainedBy(Or(Term("s"), Phrase("s", "t")), Maxgaps(4, Or(Ordered(Term("a"), Term("b")), Ordered(Term("c"), Term("d")))));
        IntervalsSource expected = Or(ContainedBy(Or(Term("s"), Phrase("s", "t")), Maxgaps(4, Ordered(Term("a"), Term("b")))), ContainedBy(Or(Term("s"), Phrase("s", "t")), Maxgaps(4, Ordered(Term("c"), Term("d")))));
        AssertEquals(expected, actual);
    }

    public virtual void TestContaining()
    {
        // the 'big' interval should not be minimized, the 'small' one should be
        // CONTAINING(MAXGAPS/4(or(ORDERED("a", "b"), ORDERED("c", "d"))), or("s", BLOCK("s", "t")))
        // => or(CONTAINING(MAXGAPS/4(ORDERED("a", "b")), or("s", BLOCK("s", "t"))),
        //       CONTAINING(MAXGAPS/4(ORDERED("c", "d")), or("s", BLOCK("s", "t"))))
        IntervalsSource actual = Containing(Maxgaps(4, Or(Ordered(Term("a"), Term("b")), Ordered(Term("c"), Term("d")))), Or(Term("s"), Phrase("s", "t")));
        IntervalsSource expected = Or(Containing(Maxgaps(4, Ordered(Term("a"), Term("b"))), Or(Term("s"), Phrase("s", "t"))), Containing(Maxgaps(4, Ordered(Term("c"), Term("d"))), Or(Term("s"), Phrase("s", "t"))));
        AssertEquals(expected, actual);
    }

    public virtual void TestNotContainedBy()
    {
        // the 'small' alternatives are separate sources, but an interval of one survives only if it is
        // not contained by any of the 'big' alternatives, so those exclusions are applied in turn
        // NOT_CONTAINED_BY(or(BLOCK("a", "b"), "a"), or(BLOCK("c", "d"), "d"))
        // => or(NOT_CONTAINED_BY(NOT_CONTAINED_BY(BLOCK("a", "b"), ...), ...),
        // NOT_CONTAINED_BY(NOT_CONTAINED_BY("a", ...), ...))
        IntervalsSource actual = NotContainedBy(Or(Phrase("a", "b"), Term("a")), Or(Phrase("c", "d"), Term("d")));
        AssertEquals(2, Alternatives(actual));
        AssertTrue(actual.ToString(), actual.ToString().Contains("NOT_CONTAINED_BY(NOT_CONTAINED_BY(", StringComparison.Ordinal));
    }

    public virtual void TestNotContaining()
    {
        // the 'big' interval should not be minimized, the 'small' one should be
        // NOT_CONTAINING(or(BLOCK("a", "b"), "a"), or(BLOCK("c", "d"), "d"))
        // => or(NOT_CONTAINING(BLOCK("a", "b"), or(BLOCK("c", "d"), "d")), NOT_CONTAINING("a",
        // or(BLOCK("c", "d"), "d")))
        IntervalsSource actual = NotContaining(Or(Phrase("a", "b"), Term("a")), Or(Phrase("c", "d"), Term("d")));
        IntervalsSource expected = Or(NotContaining(Phrase("a", "b"), Or(Phrase("c", "d"), Term("d"))), NotContaining(Term("a"), Or(Phrase("c", "d"), Term("d"))));
        AssertEquals(expected, actual);
    }

    public virtual void TestBlockedRewrites()
    {
        IntervalsSource actual = Phrase(Term("a"), Or(false, Phrase("b", "c"), Term("c")));
        IntervalsSource ifRewritten = Or(Phrase("a", "b", "c"), Phrase("a", "c"));
        AssertNotEquals(ifRewritten, actual);
    }

    // The number of separate sources that a maxgaps source was rewritten into
    private static int Alternatives(IntervalsSource source)
    {
        return source is DisjunctionIntervalsSource disjunction ? disjunction.subSources.Count : 1;
    }

    public virtual void TestFixedWidthAlternativesAreGrouped()
    {
        IntervalsSource source = Maxgaps(5, Intervals.Unordered(Term("a"), Or(Phrase("b", "c"), Phrase("d", "e"), Term("f"), Term("g"))));
        // one group of width 2, one of width 1
        AssertEquals(2, Alternatives(source));
    }

    public virtual void TestFixedWidthGroupingShrinksCrossProduct()
    {
        IntervalsSource left = Or(Term("a"), Prefix(new Lucene.Util.BytesRef("b")), Phrase("c", "d"), Phrase("e", "f"), Phrase("g", "h", "i"));
        IntervalsSource right = Or(Phrase("j", "k"), Phrase("l", "m"), Term("n"), Phrase("o", "p", "q"));
        // 3 widths on each side
        AssertEquals(9, Alternatives(Maxgaps(3, Intervals.Unordered(left, right))));
    }

    public virtual void TestFixedWidthIsCarriedThroughWrappers()
    {
        IntervalsSource wrapped = Or(Maxgaps(0, Phrase("a", "b")), Containing(Phrase("c", "d"), Term("c")), Phrase("e", "f"));
        AssertEquals(1, Alternatives(Maxgaps(3, Intervals.Unordered(Term("x"), wrapped))));
    }

    public virtual void TestVariableWidthAlternativesAreNotGrouped()
    {
        IntervalsSource variable = Or(Maxwidth(5, Intervals.Ordered(Term("a"), Term("b"))), Term("c"));
        IntervalsSource variable2 = Intervals.Ordered(Term("d"), Term("e"));
        AssertEquals(4, Alternatives(Maxgaps(3, Intervals.Unordered(Term("x"), Or(variable, variable2, Phrase("f", "g"))))));
    }

    public virtual void TestMaxExtent()
    {
        AssertEquals(1, Term("a").MaxExtent());
        AssertEquals(2, Phrase("a", "b").MaxExtent());
        AssertEquals(3, Or(Term("a"), Phrase("a", "b", "c")).MaxExtent());
        AssertEquals(int.MaxValue, Intervals.Ordered(Term("a"), Term("b")).MaxExtent());
        AssertEquals(4, Maxwidth(4, Intervals.Ordered(Term("a"), Term("b"))).MaxExtent());
        AssertEquals(2, Containing(Phrase("a", "b"), Term("a")).MaxExtent());
        AssertEquals(int.MaxValue, Intervals.Extend(Intervals.Ordered(Term("a"), Term("b")), 1, 1).MaxExtent());
    }

    public virtual void TestExtendedBeforeIsNotFixedWidth()
    {
        // extend(court, 1, 0) is clamped at the start of a document, so it must not be grouped with
        // the fixed-width phrase(court, order)
        IntervalsSource disjunction = Or(Intervals.Extend(Term("court"), 1, 0), Phrase("court", "order"));
        IntervalsSource source = Intervals.Unordered(disjunction, Term("ruling"));
        AssertEquals(2, Alternatives(Maxgaps(2, source)));
    }

    public virtual void TestMaxGapsExpandsNextToVariableWidthClause()
    {
        IntervalsSource source = Intervals.Unordered(Or(Term("a"), Term("b")), Term("c"), Ordered(Term("e"), Term("f")));
        // which of a and b is chosen can change the gaps around the variable-width clause
        AssertEquals(2, Alternatives(Maxgaps(2, source)));
        // without a limit the unordered source never groups
        AssertEquals(2, source.PullUpDisjunctions(int.MaxValue).Count);
        AssertEquals(2, Alternatives(Containing(source, Term("x"))));
        AssertEquals(2, Alternatives(Maxgaps(2, Containing(source, Term("x")))));
    }

    public virtual void TestMaxGapsGroupsOnlyCombinationsOfFixedWidthSources()
    {
        IntervalsSource source = Intervals.Unordered(Or(Term("a"), Term("b")), Or(Term("c"), Term("d"), Ordered(Term("e"), Term("f"))));
        // [or(a,b), or(c,d)] is grouped, [or(a,b), ORDERED(e,f)] is split into a and b
        AssertEquals(3, Alternatives(Maxgaps(2, source)));
    }

    public virtual void TestExpansionFallsBackToGroupingWhenTooLarge()
    {
        IntervalsSource source = Intervals.Unordered(Or(Term("a"), Term("b"), Term("c")), Or(Term("d"), Term("e"), Term("f")), Ordered(Term("x"), Term("y")));
        int maxClauseCount = IndexSearcher.GetMaxClauseCount();
        try
        {
            IndexSearcher.SetMaxClauseCount(4);
            // splitting 3 x 3 alternatives would make too many sources, so they stay grouped
            AssertEquals(1, Alternatives(Maxgaps(2, source)));
            AssertEquals(1, Alternatives(Containing(source, Term("x"))));
        }
        finally
        {
            IndexSearcher.SetMaxClauseCount(maxClauseCount);
        }
    }

    public virtual void TestNestedExpansionFallsBackToGroupingWhenTooLarge()
    {
        IntervalsSource inner = Intervals.Ordered(Or(Term("a"), Term("b"), Term("c")), Or(Term("d"), Term("e"), Term("f")));
        int maxClauseCount = IndexSearcher.GetMaxClauseCount();
        try
        {
            IndexSearcher.SetMaxClauseCount(4);
            AssertEquals(1, Alternatives(Maxgaps(2, Intervals.Ordered(inner, Term("x")))));
        }
        finally
        {
            IndexSearcher.SetMaxClauseCount(maxClauseCount);
        }
    }

    public virtual void TestExpansionIsCountedAcrossWidthGroups()
    {
        // two groups of alternatives that would each make 4 sources, which is 8 in all
        IntervalsSource source = Intervals.Ordered(Or(Term("a"), Term("b"), Phrase("a", "a"), Phrase("b", "b")), Or(Term("c"), Term("d")));
        int maxClauseCount = IndexSearcher.GetMaxClauseCount();
        try
        {
            IndexSearcher.SetMaxClauseCount(4);
            AssertEquals(2, Alternatives(Containing(source, Term("x"))));
        }
        finally
        {
            IndexSearcher.SetMaxClauseCount(maxClauseCount);
        }
    }
}