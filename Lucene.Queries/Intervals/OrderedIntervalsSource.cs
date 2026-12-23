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
        IList<IntervalsSource> deduplicated = new List<IntervalsSource>();
        IList<IntervalsSource> current = new List<IntervalsSource>();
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
        if (deduplicated.Count == 1 && deduplicated[0] is RepeatingIntervalsSource ris)
        {
            ris.SetName("ORDERED");
        }

        return deduplicated;
    }

    private OrderedIntervalsSource(IList<IntervalsSource> sources) : this(sources, int.MaxValue)
    {
    }

    private OrderedIntervalsSource(IList<IntervalsSource> sources, int maxGaps) : base(sources, maxGaps)
    {
    }

    protected override IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators, MatchCallback onMatch)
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

    public override int MaxExtent()
    {
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        int limit = Math.Min(maxGaps, this.maxGaps);
        return Disjunctions.PullUp(subSources, maxGaps != Disjunctions.UNLIMITED_GAPS, (s) => new OrderedIntervalsSource(s, limit));
    }

    public override int GetHashCode()
    {
        return Objects.Hash(subSources, maxGaps);
    }

    public override bool Equals(object other)
    {
        if (other is OrderedIntervalsSource s)
        {
            return maxGaps == s.maxGaps && Objects.Equals(subSources, s.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "ORDERED(" + subSources.Stream().Map(v=>v.ToString()).Collect(Collectors.Joining(",")) + ")";
    }

    private class OrderedIntervalIterator : ConjunctionIntervalIterator
    {
        internal int start = -1, end = -1, i = 1;
        internal int slop;
        internal readonly MatchCallback onMatch;
        public OrderedIntervalIterator(IReadOnlyList<IntervalIterator> subIntervals, MatchCallback onMatch) : base(subIntervals)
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

        // Each pass through the outer loop is a 'round': the candidates that share the same last
        // sub-interval, from widest to narrowest. The narrowest candidate that onMatch accepts is
        // returned, so a candidate that is rejected cannot hide a wider one that is not.
        public override int NextInterval()
        {
            start = end = slop = IntervalIterator.NO_MORE_INTERVALS;
            int lastStart = int.MaxValue;
            var subIterators = this.subIterators;
            int currentIndex = i;
            rounds:
            while (true)
            {
                int prevEnd = subIterators[currentIndex - 1].End();
                while (true)
                {
                    if (prevEnd >= lastStart)
                    {
                        if (Finished(lastStart))
                        {
                            i = currentIndex;
                            return start;
                        }

                        lastStart = int.MaxValue;
                        goto rounds;
                    }

                    if (currentIndex == subIterators.Count)
                    {
                        break;
                    }

                    IntervalIterator current = subIterators[currentIndex];
                    // once a candidate has been looked at, lastStart is the start of its last sub-interval,
                    // and a sub-interval that is already past the previous one is kept rather than advanced
                    if (lastStart != int.MaxValue && current.Start() > prevEnd)
                    {
                        break;
                    }

                    int currentStart;
                    do
                    {
                        if (current.End() >= lastStart || (currentStart = current.NextInterval()) == IntervalIterator.NO_MORE_INTERVALS)
                        {
                            if (Finished(lastStart))
                            {
                                i = currentIndex;
                                return start;
                            }

                            lastStart = int.MaxValue;
                            goto rounds;
                        }
                    }
                    while (currentStart <= prevEnd);
                    currentIndex++;
                    prevEnd = current.End();
                }

                var first = subIterators[0];
                int candidateStart = first.Start();
                if (candidateStart == NO_MORE_INTERVALS)
                {
                    start = candidateStart;
                    i = currentIndex;
                    return end = NO_MORE_INTERVALS;
                }

                var last = subIterators[subIterators.Count - 1];
                int candidateEnd = last.End();
                int candidateSlop = candidateEnd - candidateStart + 1;
                // use indexed loop since this is always a random access capable list to avoid allocations
                // in a hot nested loop
                for (int j = 0, n = subIterators.Count; j < n; j++)
                {
                    candidateSlop -= subIterators[j].Width();
                }

                if (onMatch(candidateSlop))
                {
                    start = candidateStart;
                    end = candidateEnd;
                    slop = candidateSlop;
                }

                currentIndex = 1;
                if (first.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                {
                    i = currentIndex;
                    return start;
                }

                lastStart = last.Start();
            }
        }

        // A round that has accepted a candidate is over, as is one that has found nothing and cannot
        // find anything more. Otherwise every candidate was rejected, so carry on to the next round
        private bool Finished(int lastStart)
        {
            return start != NO_MORE_INTERVALS || lastStart == int.MaxValue;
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