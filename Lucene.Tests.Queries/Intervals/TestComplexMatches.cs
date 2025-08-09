using Lucene.Search;
using Lucene.Tests.Search;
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
public class TestComplexMatches : MatchesTestBase
{
    protected override string[] GetDocuments()
    {
        return new string[]
        {
            "compare computer science",
            "a b a b a"
        };
    }

    public virtual void TestWildcards()
    {
        Query q = new IntervalQuery(FIELD_WITH_OFFSETS, Intervals.Ordered(Intervals.Wildcard(new BytesRef("comp*")), Intervals.Term("science")));
        CheckMatches(q, FIELD_WITH_OFFSETS, new int[][] { new[] { 0, 1, 2, 8, 24 } });
    }

    public virtual void TestRepeatedIterators()
    {
        Query q = new IntervalQuery(FIELD_WITH_OFFSETS, Intervals.Ordered(Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("a"), Intervals.Term("b"), Intervals.Term("a")));
        CheckTermMatches(q, FIELD_WITH_OFFSETS, new TermMatch[][][] { new TermMatch[][] { }, new[] { new[] { new TermMatch(0, 0, 1), new TermMatch(1, 2, 3), new TermMatch(2, 4, 5), new TermMatch(3, 6, 7), new TermMatch(4, 8, 9) } } });
    }
}