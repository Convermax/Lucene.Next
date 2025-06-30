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
public class TestSimplifications : LuceneTestCase
{
    public virtual void TestStringPhrases()
    {
        // BLOCK(term) => term
        IntervalsSource actual = Intervals.Phrase("term");
        AssertEquals(Intervals.Term("term"), actual);
    }

    public virtual void TestSourcePhrases()
    {
        IntervalsSource actual = Intervals.Phrase(Intervals.Term("term"));
        AssertEquals(Intervals.Term("term"), actual);
    }

    public virtual void TestOrdered()
    {
        // ORDERED(term) => term
        IntervalsSource actual = Intervals.Ordered(Intervals.Term("term"));
        AssertEquals(Intervals.Term("term"), actual);
    }

    public virtual void TestOrderedWithDuplicates()
    {
        IntervalsSource actual = Intervals.Ordered(Intervals.Term("term"), Intervals.Term("term"));
        AssertEquals("ORDERED(term,term)", actual.ToString());
        actual = Intervals.Ordered(Intervals.Term("term"), Intervals.Term("term"), Intervals.Term("bar"));
        AssertEquals("ORDERED(term,term,bar)", actual.ToString());
    }

    public virtual void TestUnordered()
    {
        // UNORDERED(term) => term
        IntervalsSource actual = Intervals.Unordered(Intervals.Term("term"));
        AssertEquals(Intervals.Term("term"), actual);
    }

    public virtual void TestUnorderedWithDuplicates()
    {
        IntervalsSource actual = Intervals.Unordered(Intervals.Term("term"), Intervals.Term("term"));
        AssertEquals("UNORDERED(term,term)", actual.ToString());
        actual = Intervals.Unordered(Intervals.Term("term"), Intervals.Term("term"), Intervals.Term("bar"));
        AssertEquals("UNORDERED(term,term,bar)", actual.ToString());
    }

    public virtual void TestUnorderedOverlaps()
    {
        // UNORDERED_NO_OVERLAPS(term, term) => ORDERED(term, term)
        IntervalsSource actual = Intervals.UnorderedNoOverlaps(Intervals.Term("term"), Intervals.Term("term"));
        AssertEquals(Intervals.Ordered(Intervals.Term("term"), Intervals.Term("term")), actual);
    }

    public virtual void TestDisjunctionSingleton()
    {
        IntervalsSource actual = Intervals.Or(Intervals.Term("a"));
        AssertEquals(Intervals.Term("a"), actual);
    }

    public virtual void TestDisjunctionRemovesDuplicates()
    {
        // or(a, b, a) => or(a, b)
        IntervalsSource actual = Intervals.Or(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("a"));
        AssertEquals(Intervals.Or(Intervals.Term("a"), Intervals.Term("b")), actual);
    }

    public virtual void TestPhraseSimplification()
    {
        // BLOCK(BLOCK(a, b), c) => BLOCK(a, b, c)
        IntervalsSource actual = Intervals.Phrase(Intervals.Phrase(Intervals.Term("a"), Intervals.Term("b")), Intervals.Term("c"));
        AssertEquals(Intervals.Phrase(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("c")), actual);
        // BLOCK(a, BLOCK(b, BLOCK(c, d))) => BLOCK(a, b, c, d)
        actual = Intervals.Phrase(Intervals.Term("a"), Intervals.Phrase(Intervals.Term("b"), Intervals.Phrase(Intervals.Term("c"), Intervals.Term("d"))));
        AssertEquals(Intervals.Phrase(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("c"), Intervals.Term("d")), actual);
    }

    public virtual void TestDisjunctionSimplification()
    {
        // or(a, or(b, or(c, d))) => or(a, b, c, d)
        IntervalsSource actual = Intervals.Or(Intervals.Term("a"), Intervals.Or(Intervals.Term("b"), Intervals.Or(Intervals.Term("c"), Intervals.Term("d"))));
        AssertEquals(Intervals.Or(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("c"), Intervals.Term("d")), actual);
    }

    public virtual void TestMinShouldMatchSimplifications()
    {
        IntervalsSource expected = Intervals.Unordered(Intervals.Term("a"), Intervals.Term("b"));
        AssertEquals(expected, Intervals.AtLeast(2, Intervals.Term("a"), Intervals.Term("b")));
        AssertEquals("NOMATCH(Too few sources to match minimum of [3]: [a, b])", Intervals.AtLeast(3, Intervals.Term("a"), Intervals.Term("b")).ToString());
    }
}