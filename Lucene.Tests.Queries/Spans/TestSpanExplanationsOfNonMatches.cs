using Lucene.Search;
using Lucene.Tests.Search;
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
public class TestSpanExplanationsOfNonMatches : TestSpanExplanations
{
    /// <summary>
    /// Overrides superclass to ignore matches and focus on non-matches
    /// </summary>
    /// <remarks>@seeCheckHits#checkNoMatchExplanations</remarks>
    public override void Qtest(Query q, int[] expDocNrs)
    {
        CheckHits.CheckNoMatchExplanations(q, FIELD, searcher, expDocNrs);
    }
}