using Lucene.Index;
using Lucene.Search;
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
internal class NoMatchIntervalsSource : IntervalsSource
{
    internal readonly string reason;
    internal NoMatchIntervalsSource(string reason)
    {
        this.reason = reason;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        return null;
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        return null;
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
    }

    public override int MinExtent()
    {
        return 0;
    }

    public override int MaxExtent()
    {
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.Singleton<IntervalsSource>(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        NoMatchIntervalsSource that = (NoMatchIntervalsSource)(o);
        return Objects.Equals(reason, that.reason);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(reason);
    }

    public override string ToString()
    {
        return "NOMATCH(" + reason + ")";
    }
}