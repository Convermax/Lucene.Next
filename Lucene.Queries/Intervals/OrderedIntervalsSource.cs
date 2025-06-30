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
internal class OrderedIntervalsSource : MinimizingConjunctionIntervalsSource
{
    internal static IntervalsSource Build(IList<IntervalsSource> sources)
    {
        if (sources.Count == 1)
        {
            return sources[0];
        }

        IList<IntervalsSource> rewritten = Deduplicate(sources);
        if (rewritten.Count == 1)
        {
            return rewritten[0];
        }

        return new OrderedIntervalsSource(rewritten);
    }

    private static IList<IntervalsSource> Deduplicate(IList<IntervalsSource> sources)
    {
        IList<IntervalsSource> deduplicated = new List();
        IList<IntervalsSource> current = new List();
        foreach (IntervalsSource source in sources)
        {
            if (current.Count == 0 || current[0].Equals(source))
            {
                current.Add(source);
            }
            else
            {
                deduplicated.Add(RepeatingIntervalsSource.Build(current[0], current.Count));
                current.Clear();
                current.Add(source);
            }
        }

        deduplicated.Add(RepeatingIntervalsSource.Build(current[0], current.Count));
        if (deduplicated.Count == 1 && deduplicated[0] is RepeatingIntervalsSource)
        {
            ((RepeatingIntervalsSource)(deduplicated[0])).SetName("ORDERED");
        }

        return deduplicated;
    }

    private OrderedIntervalsSource(IList<IntervalsSource> sources) : base(sources)
    {
    }

    protected override IntervalIterator Combine(IList<IntervalIterator> iterators, MatchCallback onMatch)
    {
        return new OrderedIntervalIterator(iterators, onMatch);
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

    public override Collection<IntervalsSource> PullUpDisjunctions()
    {
        return Disjunctions.PullUp(subSources, OrderedIntervalsSource.New());
    }

    public override int GetHashCode()
    {
        return Objects.GetHashCode(subSources);
    }

    public override bool Equals(object other)
    {
        if (other is OrderedIntervalsSource == false)
            return false;
        OrderedIntervalsSource s = (OrderedIntervalsSource)(other);
        return Objects.Equals(subSources, s.subSources);
    }

    public override string ToString()
    {
        return "ORDERED(" + subSources.Stream().Map(IntervalsSource.ToString()).Collect(Collectors.Joining(",")) + ")";
    }

    private class OrderedIntervalIterator : ConjunctionIntervalIterator
    {
        internal int start = -1, end = -1, i = 1;
        internal int slop;
        internal readonly MatchCallback onMatch;
        private OrderedIntervalIterator(IList<IntervalIterator> subIntervals, MatchCallback onMatch) : base(subIntervals)
        {
            this.onMatch = onMatch;
        }

        public override int Start()
        {
            return start;
        }

        public override int End()
        {
            return end;
        }

        public override int NextInterval()
        {
            start = end = slop = IntervalIterator.NO_MORE_INTERVALS;
            int lastStart = int.MaxValue;
            bool minimizing = false;
            while (true)
            {
                while (true)
                {
                    if (subIterators[i - 1].End() >= lastStart)
                    {
                        return start;
                    }

                    if (i == subIterators.Count || (minimizing && subIterators[i].Start() > subIterators[i - 1].End()))
                    {
                        break;
                    }

                    do
                    {
                        if (subIterators[i].End() >= lastStart || subIterators[i].NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                        {
                            return start;
                        }
                    }
                    while (subIterators[i].Start() <= subIterators[i - 1].End());
                    i++;
                }

                start = subIterators[0].Start();
                if (start == NO_MORE_INTERVALS)
                {
                    return end = NO_MORE_INTERVALS;
                }

                end = subIterators[subIterators.Count - 1].End();
                slop = end - start + 1;
                foreach (IntervalIterator subIterator in subIterators)
                {
                    slop -= subIterator.Width();
                }

                onMatch.OnMatch();
                lastStart = subIterators[subIterators.Count - 1].Start();
                i = 1;
                if (subIterators[0].NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                {
                    return start;
                }

                minimizing = true;
            }
        }

        public override int Gaps()
        {
            return slop;
        }

        protected override void Reset()
        {
            subIterators[0].NextInterval();
            i = 1;
            start = end = slop = -1;
        }
    }
}