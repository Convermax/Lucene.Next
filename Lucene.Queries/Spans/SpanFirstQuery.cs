using static Lucene.Queries.Spans.FilterSpans;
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
public class SpanFirstQuery : SpanPositionRangeQuery
{
    /// <summary>
    /// Construct a SpanFirstQuery matching spans in <code>match</code> whose end position is less than
    /// or equal to <code>end</code>.
    /// </summary>
    public SpanFirstQuery(SpanQuery match, int end) : base(match, 0, end)
    {
    }

    protected override AcceptStatus AcceptPosition(Spans spans)
    {
        if (Asserts.Enabled && !(spans.StartPosition() != spans.EndPosition()))
            throw new InvalidOperationException("start equals end: " + spans.StartPosition());
        if (spans.StartPosition() >= end)
            return AcceptStatus.NO_MORE_IN_CURRENT_DOC;
        else if (spans.EndPosition() <= end)
            return AcceptStatus.YES;
        else
            return AcceptStatus.NO;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanFirst(");
        buffer.Append(match.ToString(field));
        buffer.Append(", ");
        buffer.Append(end);
        buffer.Append(")");
        return buffer.ToString();
    }
}