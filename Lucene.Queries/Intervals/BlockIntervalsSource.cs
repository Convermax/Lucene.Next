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
internal class BlockIntervalsSource : ConjunctionIntervalsSource
{
    internal static IntervalsSource Build(IList<IntervalsSource> subSources)
    {
        if (subSources.Count == 1)
        {
            return subSources[0];
        }

        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUp(subSources, true, (s) => new BlockIntervalsSource(s)));
    }

    private static IList<IntervalsSource> Flatten(IList<IntervalsSource> sources)
    {
        IList<IntervalsSource> flattened = new List<IntervalsSource>();
        foreach (IntervalsSource s in sources)
        {
            if (s is BlockIntervalsSource bis)
            {
                // Block sources can be flattened because they do not increase the gap (gap = 0)
                flattened.AddAll(bis.subSources);
            }
            else
            {
                flattened.Add(s);
            }
        }

        return flattened;
    }

    private BlockIntervalsSource(IList<IntervalsSource> sources) : base(Flatten(sources))
    {
    }

    protected override IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators)
    {
        return new BlockIntervalIterator(iterators);
    }

    public override int MinExtent()
    {
        int minExtent = 0;
        foreach (IntervalsSource subSource in subSources)
        {
            minExtent += subSource.MinExtent();
        }

        return minExtent;
    }

    public override int MaxExtent()
    {
        long maxExtent = 0;
        foreach (IntervalsSource subSource in subSources)
        {
            maxExtent += subSource.MaxExtent();
        }

        return (int)Math.Min(maxExtent, int.MaxValue);
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        // Disjunctions already pulled up in build()
        return Collections.SingletonList<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(subSources.Select(v=>v.GetHashCode()));
    }

    public override bool Equals(object other)
    {
        if (other is BlockIntervalsSource b)
        {
            return Objects.Equals(this.subSources, b.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "BLOCK(" + subSources.Stream().Map(v=>v.ToString()).Collect(Collectors.Joining(",")) + ")";
    }

    private class BlockIntervalIterator : ConjunctionIntervalIterator
    {
        internal int start = -1, end = -1;
        internal BlockIntervalIterator(IReadOnlyList<IntervalIterator> subIterators) : base(subIterators)
        {
        }

        public override int Start()
        {
            return start;
        }

        public override int End()
        {
            return end;
        }

        public override int Gaps()
        {
            return 0;
        }

        public override int NextInterval()
        {
            if (subIterators[0].NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                return start = end = IntervalIterator.NO_MORE_INTERVALS;
            int i = 1;
            while (i < subIterators.Count)
            {
                while (subIterators[i].Start() <= subIterators[i - 1].End())
                {
                    if (subIterators[i].NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                        return start = end = IntervalIterator.NO_MORE_INTERVALS;
                }

                if (subIterators[i].Start() == subIterators[i - 1].End() + 1)
                {
                    i = i + 1;
                }
                else
                {
                    if (subIterators[0].NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                        return start = end = IntervalIterator.NO_MORE_INTERVALS;
                    i = 1;
                }
            }

            start = subIterators[0].Start();
            end = subIterators[subIterators.Count - 1].End();
            return start;
        }

        protected override void Reset()
        {
            start = end = -1;
        }
    }
}