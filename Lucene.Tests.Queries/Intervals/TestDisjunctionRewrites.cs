using static Lucene.Queries.Intervals.Intervals;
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
        // the 'big' interval should not be minimized, the 'small' one should be
        // NOT_CONTAINED_BY(or(BLOCK("a", "b"), "a"), or(BLOCK("c", "d"), "d"))
        // => or(NOT_CONTAINED_BY(or(BLOCK("a", "b"), "a"), BLOCK("c", "d"))),
        // NOT_CONTAINED_BY(or(BLOCK("a", "b"), "a"), "d"))
        IntervalsSource actual = NotContainedBy(Or(Phrase("a", "b"), Term("a")), Or(Phrase("c", "d"), Term("d")));
        IntervalsSource expected = Or(NotContainedBy(Or(Phrase("a", "b"), Term("a")), Phrase("c", "d")), NotContainedBy(Or(Phrase("a", "b"), Term("a")), Term("d")));
        AssertEquals(expected, actual);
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

    public virtual void TestFixedWidthAlternativesAreGrouped()
    {
        IntervalsSource source = Intervals.Unordered(Term("a"), Or(Phrase("b", "c"), Phrase("d", "e"), Term("f"), Term("g")));
        // one group of width 2, one of width 1
        AssertEquals(2, source.PullUpDisjunctions().Count);
    }

    public virtual void TestFixedWidthGroupingShrinksCrossProduct()
    {
        IntervalsSource left = Or(Term("a"), Prefix(new Lucene.Util.BytesRef("b")), Phrase("c", "d"), Phrase("e", "f"), Phrase("g", "h", "i"));
        IntervalsSource right = Or(Phrase("j", "k"), Phrase("l", "m"), Term("n"), Phrase("o", "p", "q"));
        // 3 widths on each side
        AssertEquals(9, Intervals.Unordered(left, right).PullUpDisjunctions().Count);
        AssertEquals(9, Maxgaps(3, Intervals.Unordered(left, right)).PullUpDisjunctions().Count);
    }

    public virtual void TestFixedWidthIsCarriedThroughWrappers()
    {
        IntervalsSource wrapped = Or(Maxgaps(0, Phrase("a", "b")), Containing(Phrase("c", "d"), Term("c")), Phrase("e", "f"));
        AssertEquals(1, Intervals.Unordered(Term("x"), wrapped).PullUpDisjunctions().Count);
    }

    public virtual void TestVariableWidthAlternativesAreNotGrouped()
    {
        IntervalsSource variable = Or(Maxwidth(5, Intervals.Ordered(Term("a"), Term("b"))), Term("c"));
        IntervalsSource variable2 = Intervals.Ordered(Term("d"), Term("e"));
        AssertEquals(4, Intervals.Unordered(Term("x"), Or(variable, variable2, Phrase("f", "g"))).PullUpDisjunctions().Count);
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
        AssertEquals(2, source.PullUpDisjunctions().Count);
    }
}