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
internal class ExtendedIntervalsSource : IntervalsSource
{
    internal readonly IntervalsSource source;
    private readonly int before;
    private readonly int after;
    internal ExtendedIntervalsSource(IntervalsSource source, int before, int after)
    {
        this.source = source;
        this.before = before;
        this.after = after;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator @in = source.Intervals(field, ctx);
        if (@in == null)
        {
            return null;
        }

        return new ExtendedIntervalIterator(@in, before, after);
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IntervalMatchesIterator @in = source.Matches(field, ctx, doc);
        if (@in == null)
        {
            return null;
        }

        IntervalMatchesIterator inNoOffsets = new AnonymousIntervalMatchesIterator(@in);
        IntervalIterator wrapped = new ExtendedIntervalIterator(IntervalMatches.WrapMatches(inNoOffsets, doc), before, after);
        return IntervalMatches.AsMatches(wrapped, inNoOffsets, doc);
    }

    private sealed class AnonymousIntervalMatchesIterator : IntervalMatchesIterator
    {
        internal IntervalMatchesIterator @delegate;
        public int Gaps()
        {
            return @delegate.Gaps();
        }

        public int Width()
        {
            return @delegate.Width();
        }

        public bool Next()
        {
            return @delegate.Next();
        }

        public int StartPosition()
        {
            return @delegate.StartPosition();
        }

        public int EndPosition()
        {
            return @delegate.EndPosition();
        }

        public int StartOffset()
        {
            // We could return this:
            // before > 0 ? -1 : in.startOffset();
            // but keep it consistent for start/end offset:
            return -1;
        }

        public int EndOffset()
        {
            // We could return this:
            // after > 0 ? -1 : in.startOffset();
            // but keep it consistent for start/end offset:
            return -1;
        }

        public MatchesIterator GetSubMatches()
        {
            return @delegate.GetSubMatches();
        }

        public Query GetQuery()
        {
            return @delegate.GetQuery();
        }

        public AnonymousIntervalMatchesIterator(IntervalMatchesIterator @in)
        {
            @delegate = @in;
        }
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        source.Visit(field, visitor);
    }

    public override int MinExtent()
    {
        int minExtent = before + source.MinExtent() + after;
        if (minExtent < 0)
        {
            return int.MaxValue;
        }

        return minExtent;
    }

    public override int MaxExtent()
    {
        if (before > 0)
        {
            // the start is clamped to 0, so intervals near the start of a document can be shorter
            return int.MaxValue;
        }

        long maxExtent = (long)before + source.MaxExtent() + after;
        return (int)Math.Max(0, Math.Min(maxExtent, int.MaxValue));
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        ICollection<IntervalsSource> inner = source.PullUpDisjunctions(maxGaps);
        if (inner.Count == 0)
        {
            return Collections.SingletonList<IntervalsSource>(this);
        }

        return inner.Stream().Map(((s) =>(IntervalsSource) new ExtendedIntervalsSource(s, before, after))).Collect(Collectors.ToSet<IntervalsSource>());
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ExtendedIntervalsSource that = (ExtendedIntervalsSource)(o);
        return before == that.before && after == that.after && Objects.Equals(source, that.source);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(source?.GetHashCode() ?? 0, before.GetHashCode(), after.GetHashCode());
    }

    public override string ToString()
    {
        return "EXTEND(" + source + "," + before + "," + after + ")";
    }
}