using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Search;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Queries.Spans.FilterSpans;

namespace Lucene.Queries.Spans;
public class SpanPositionRangeQuery : SpanPositionCheckQuery
{
    protected int start;
    protected int end;
    public SpanPositionRangeQuery(SpanQuery match, int start, int end) : base(match)
    {
        this.start = start;
        this.end = end;
    }

    protected override AcceptStatus AcceptPosition(Spans spans)
    {
        if (Asserts.Enabled && !(spans.StartPosition() != spans.EndPosition()))
            throw new InvalidOperationException("spans.StartPosition()!=spans.EndPosition()");
        AcceptStatus res = (spans.StartPosition() >= end) ? AcceptStatus.NO_MORE_IN_CURRENT_DOC : (spans.StartPosition() >= start && spans.EndPosition() <= end) ? AcceptStatus.YES : AcceptStatus.NO;
        return res;
    }

    /// <summary>
    /// </summary>
    /// <returns>The minimum position permitted in a match</returns>
    public virtual int GetStart()
    {
        return start;
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum end position permitted in a match.</returns>
    public virtual int GetEnd()
    {
        return end;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanPosRange(");
        buffer.Append(match.ToString(field));
        buffer.Append(", ").Append(start).Append(", ");
        buffer.Append(end);
        buffer.Append(")");
        return buffer.ToString();
    }

    public override bool Equals(Query o)
    {
        if (!base.Equals(o))
        {
            return false;
        }

        SpanPositionRangeQuery other = (SpanPositionRangeQuery)(o);
        return this.end == other.end && this.start == other.start;
    }

    public override int GetHashCode()
    {
        int h = base.GetHashCode() ^ end;
        h = (h * 127) ^ start;
        return h;
    }
}