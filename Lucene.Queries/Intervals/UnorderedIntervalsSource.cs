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
internal class UnorderedIntervalsSource : MinimizingConjunctionIntervalsSource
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

        return new UnorderedIntervalsSource(rewritten);
    }

    private static IList<IntervalsSource> Deduplicate(IList<IntervalsSource> sources)
    {
        // preserve order for testing
        Dictionary<IntervalsSource, int> counts = new LinkedHashMap<IntervalsSource, int>();
        foreach (IntervalsSource source in sources)
        {
            counts.Compute(source, ((_, v) => v == null ? 1 : v + 1));
        }

        IList<IntervalsSource> deduplicated = new List<IntervalsSource>();
        foreach (IntervalsSource source in counts.KeySet())
        {
            deduplicated.Add(RepeatingIntervalsSource.Build(source, counts[source]));
        }

        if (deduplicated.Count == 1 && deduplicated[0] is RepeatingIntervalsSource ris)
        {
            ris.SetName("UNORDERED");
        }

        return deduplicated;
    }

    private UnorderedIntervalsSource(IList<IntervalsSource> sources) : base(sources)
    {
    }

    protected override IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators, MatchCallback onMatch)
    {
        return new UnorderedIntervalIterator(iterators, onMatch);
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
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions()
    {
        return Disjunctions.PullUp(subSources, v=> new UnorderedIntervalsSource(v));
    }

    public override int GetHashCode()
    {
        return Objects.Hash(this.subSources.Select(v=>v.GetHashCode()));
    }

    public override bool Equals(object other)
    {
        if (other is UnorderedIntervalsSource o)
        {
            return Objects.Equals(this.subSources, o.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "UNORDERED(" + subSources.Stream().Map(v=>v.ToString()).Collect(Collectors.Joining(",")) + ")";
    }

    private class UnorderedIntervalIterator : ConjunctionIntervalIterator
    {
        private readonly PriorityQueue<IntervalIterator> queue;
        private readonly IntervalIterator[] subIterators;
        private readonly MatchCallback onMatch;
        internal int start = -1, end = -1, slop, queueEnd;
        internal UnorderedIntervalIterator(IReadOnlyList<IntervalIterator> subIterators, MatchCallback onMatch) : base(subIterators)
        {
            this.queue = PriorityQueue.UsingComparator(subIterators.Count, Comparator.ComparingInt<IntervalIterator>(it => it.Start()).ThenComparing(Comparator.ComparingInt<IntervalIterator>(it => it.End()).Reversed()));
            this.subIterators = new IntervalIterator[subIterators.Count];
            this.onMatch = onMatch;
            for (int i = 0; i < subIterators.Count; i++)
            {
                this.subIterators[i] = subIterators[i];
            }
        }

        public override int Start()
        {
            return start;
        }

        public override int End()
        {
            return end;
        }

        internal virtual void UpdateRightExtreme(IntervalIterator it)
        {
            int itEnd = it.End();
            if (itEnd > queueEnd)
            {
                queueEnd = itEnd;
            }
        }

        public override int NextInterval()
        {
            // first, find a matching interval
            while (this.queue.Count() == subIterators.Length && queue.Top().Start() == start)
            {
                IntervalIterator it = queue.Pop();
                if (it != null && it.NextInterval() != IntervalIterator.NO_MORE_INTERVALS)
                {
                    queue.Add(it);
                    UpdateRightExtreme(it);
                }
            }

            if (this.queue.Count() < subIterators.Length)
                return start = end = IntervalIterator.NO_MORE_INTERVALS;
            // then, minimize it
            do
            {
                start = queue.Top().Start();
                end = queueEnd;
                slop = Width();
                foreach (IntervalIterator subit in subIterators)
                {
                    slop -= subit.Width();
                }

                onMatch();
                if (queue.Top().End() == end)
                {
                    return start;
                }

                IntervalIterator it = queue.Pop();
                if (it != null && it.NextInterval() != IntervalIterator.NO_MORE_INTERVALS)
                {
                    queue.Add(it);
                    UpdateRightExtreme(it);
                }
            }
            while (this.queue.Count() == subIterators.Length && end == queueEnd);
            return start;
        }

        public override int Gaps()
        {
            return slop;
        }

        protected override void Reset()
        {
            queueEnd = start = end = -1;
            this.queue.Clear();
            foreach (IntervalIterator it in subIterators)
            {
                if (it.NextInterval() == NO_MORE_INTERVALS)
                {
                    break;
                }

                queue.Add(it);
                UpdateRightExtreme(it);
            }
        }

        private readonly UnorderedIntervalsSource pclass;
    }
}
