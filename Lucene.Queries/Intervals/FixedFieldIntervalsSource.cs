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
internal class FixedFieldIntervalsSource : IntervalsSource
{
    private readonly string field;
    private readonly IntervalsSource source;
    internal FixedFieldIntervalsSource(string field, IntervalsSource source)
    {
        this.field = field;
        this.source = source;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        return source.Intervals(this.field, ctx);
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        return source.Matches(this.field, ctx, doc);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        source.Visit(this.field, visitor);
    }

    public override int MinExtent()
    {
        return source.MinExtent();
    }

    public override int MaxExtent()
    {
        return source.MaxExtent();
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        ICollection<IntervalsSource> inner = source.PullUpDisjunctions(maxGaps);
        if (inner.Count == 1 && ReferenceEquals(inner.First(), source))
        {
            return Collections.Singleton<IntervalsSource>(this);
        }

        return inner.Stream().Map(((s) =>(IntervalsSource) new FixedFieldIntervalsSource(field, s))).Collect(Collectors.ToSet<IntervalsSource>());
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        FixedFieldIntervalsSource that = (FixedFieldIntervalsSource)(o);
        return Objects.Equals(field, that.field) && Objects.Equals(source, that.source);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field?.GetHashCode() ?? 0, source?.GetHashCode() ?? 0);
    }

    public override string ToString()
    {
        return "FIELD(" + field + "," + source + ")";
    }
}