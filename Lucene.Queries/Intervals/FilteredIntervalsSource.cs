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
public abstract class FilteredIntervalsSource : IntervalsSource
{
    public static IntervalsSource MaxGaps(IntervalsSource @in, int maxGaps)
    {
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUp(@in, (s) => new MaxGapsClass(s, maxGaps)));
    }

    private class MaxGapsClass : FilteredIntervalsSource
    {
        private readonly int maxGaps;
        internal MaxGapsClass(IntervalsSource @in, int maxGaps) : base("MAXGAPS/" + maxGaps, @in)
        {
            this.maxGaps = maxGaps;
        }

        protected override bool Accept(IntervalIterator it)
        {
            return it.Gaps() <= maxGaps;
        }
    }

    public static IntervalsSource MaxWidth(IntervalsSource @in, int maxWidth)
    {
        return new MaxWidthClass(@in, maxWidth);
    }

    private class MaxWidthClass : FilteredIntervalsSource
    {
        private readonly int maxWidth;
        internal MaxWidthClass(IntervalsSource @in, int maxWidth) : base("MAXWIDTH/" + maxWidth, @in)
        {
            this.maxWidth = maxWidth;
        }

        protected override bool Accept(IntervalIterator it)
        {
            return (it.End() - it.Start()) + 1 <= maxWidth;
        }

        public override int MaxExtent()
        {
            return Math.Min(@in.MaxExtent(), maxWidth);
        }

        public override ICollection<IntervalsSource> PullUpDisjunctions()
        {
            return Disjunctions.PullUp(@in, ((s) => new MaxWidthClass(s, maxWidth)));
        }
    }

    private readonly string name;
    protected readonly IntervalsSource @in;
    /// <summary>
    /// Create a new FilteredIntervalsSource
    /// </summary>
    /// <param name = "name">the name of the filter</param>
    /// <param name = "in">the source to filter</param>
    public FilteredIntervalsSource(string name, IntervalsSource @in)
    {
        this.name = name;
        this.@in = @in;
    }

    /// <summary>
    /// </summary>
    /// <returns>{@code false} if the current interval should be filtered out</returns>
    protected abstract bool Accept(IntervalIterator it);
    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator i = @in.Intervals(field, ctx);
        if (i == null)
        {
            return null;
        }

        return new AnonymousIntervalFilter(i, this);
    }

    private sealed class AnonymousIntervalFilter : IntervalFilter
    {
        private readonly FilteredIntervalsSource pclass;

        public AnonymousIntervalFilter(IntervalIterator @in, FilteredIntervalsSource pclass) : base(@in)
        {
            this.pclass = pclass;
        }

        protected override bool Accept()
        {
            return this.pclass.Accept(@in);
        }
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IntervalMatchesIterator mi = @in.Matches(field, ctx, doc);
        if (mi == null)
        {
            return null;
        }

        IntervalIterator filtered = new AnonymousIntervalFilter1(IntervalMatches.WrapMatches(mi, doc), this);
        return IntervalMatches.AsMatches(filtered, mi, doc);
    }

    private sealed class AnonymousIntervalFilter1 : IntervalFilter
    {
        private readonly FilteredIntervalsSource pclass;

        public AnonymousIntervalFilter1(IntervalIterator @in, FilteredIntervalsSource pclass) : base(@in)
        {
            this.pclass = pclass;
        }

        protected override bool Accept()
        {
            return this.pclass.Accept(@in);
        }
    }

    public override int MinExtent()
    {
        return @in.MinExtent();
    }

    public override int MaxExtent()
    {
        return @in.MaxExtent();
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions()
    {
        return Collections.SingletonList<IntervalsSource>(this);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        @in.Visit(field, visitor);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o is FilteredIntervalsSource that)
        {
            return Objects.Equals(name, that.name) && Objects.Equals(@in, that.@in);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(name?.GetHashCode() ?? 0, @in?.GetHashCode() ?? 0);
    }

    public override string ToString()
    {
        return name + "(" + @in + ")";
    }
}