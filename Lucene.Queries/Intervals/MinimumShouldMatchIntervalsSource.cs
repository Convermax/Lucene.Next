using Lucene.Index;
using Lucene.Search;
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
internal class MinimumShouldMatchIntervalsSource : IntervalsSource
{
    private readonly IntervalsSource[] sources;
    private readonly int minShouldMatch;
    internal MinimumShouldMatchIntervalsSource(IntervalsSource[] sources, int minShouldMatch)
    {
        if (Asserts.Enabled && !(minShouldMatch < sources.Length))
            throw new InvalidOperationException("minShouldMatch<sources.length");
        this.sources = sources;
        this.minShouldMatch = minShouldMatch;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IList<IntervalIterator> iterators = new List<IntervalIterator>();
        foreach (IntervalsSource source in sources)
        {
            IntervalIterator it = source.Intervals(field, ctx);
            if (it != null)
            {
                iterators.Add(it);
            }
        }

        if (iterators.Count < minShouldMatch)
        {
            return null;
        }

        return new MinimumShouldMatchIntervalIterator(iterators, minShouldMatch, ((_) => true));
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        Dictionary<IntervalIterator, CachingMatchesIterator> lookup = new IdentityHashMap<IntervalIterator, CachingMatchesIterator>();
        foreach (IntervalsSource source in sources)
        {
            IntervalMatchesIterator mi = source.Matches(field, ctx, doc);
            if (mi != null)
            {
                CachingMatchesIterator cmi = new CachingMatchesIterator(mi);
                lookup.Put(IntervalMatches.WrapMatches(cmi, doc), cmi);
            }
        }

        if (lookup.Count < minShouldMatch)
        {
            return null;
        }

        MinimumShouldMatchIntervalIterator it = new MinimumShouldMatchIntervalIterator(lookup.KeySet(), minShouldMatch, MinimizingConjunctionIntervalsSource.CacheIterators(lookup.Values()));
        if (it.Advance(doc) != doc)
        {
            return null;
        }

        if (it.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
        {
            return null;
        }

        return new MinimumMatchesIterator(it, lookup);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        Query parent = new IntervalQuery(field, this);
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, parent);
        foreach (IntervalsSource source in sources)
        {
            source.Visit(field, v);
        }
    }

    public override int MinExtent()
    {
        int[] subExtents = new int[sources.Length];
        for (int i = 0; i < subExtents.Length; i++)
        {
            subExtents[i] = sources[i].MinExtent();
        }

        DummyArrays.Sort(subExtents);
        int minExtent = 0;
        for (int i = 0; i < minShouldMatch; i++)
        {
            minExtent += subExtents[i];
        }

        return minExtent;
    }

    public override int MaxExtent()
    {
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.SingletonList<IntervalsSource>(this);
    }

    public override string ToString()
    {
        return "AtLeast(" + DummyArrays.Stream(sources).Map(v=>v.ToString()).Collect(Collectors.Joining(",")) + "~" + minShouldMatch + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        MinimumShouldMatchIntervalsSource that = (MinimumShouldMatchIntervalsSource)(o);
        return minShouldMatch == that.minShouldMatch && DummyArrays.Equals(sources, that.sources);
    }

    public override int GetHashCode()
    {
        int result = Objects.Hash(minShouldMatch);
        result = 31 * result + DummyArrays.GetHashCode(sources);
        return result;
    }

    // This works as a combination of unordered-AND and OR
    // First of all, iterators are advanced using a DisjunctionDISIApproximation
    // Once positioned on a document, nextInterval() is called on each interval, and
    // those that have intervals are added to an OR-based priority queue (the background queue)
    // The top-n iterators (where n = minimumShouldMatch) are popped from this queue
    // and added to an AND-based priority queue (the proximity queue)
    // Iteration over intervals then proceeds according to the algorithm used by
    // UnorderedIntervalIterator based on intervals in the proximity queue, with
    // the one change that when an iterator is popped from the proximity queue, it
    // is inserted back into the background queue, and replaced by the top iterator
    // from the background queue.
    internal class MinimumShouldMatchIntervalIterator : IntervalIterator
    {
        private readonly DocIdSetIterator approximation;
        private readonly DisiPriorityQueue disiQueue;
        private readonly PriorityQueue<IntervalIterator> proximityQueue;
        private readonly PriorityQueue<IntervalIterator> backgroundQueue;
        private readonly float matchCost;
        private readonly int minShouldMatch;
        private readonly ICollection<IntervalIterator> currentIterators = new List<IntervalIterator>();
        private readonly MinimizingConjunctionIntervalsSource.MatchCallback onMatch;
        private int start, end, queueEnd, slop;
        private IntervalIterator lead;
        internal MinimumShouldMatchIntervalIterator(ICollection<IntervalIterator> subs, int minShouldMatch, MinimizingConjunctionIntervalsSource.MatchCallback onMatch)
        {
            this.disiQueue = new DisiPriorityQueue(subs.Count);
            float mc = 0;
            foreach (IntervalIterator it in subs)
            {
                this.disiQueue.Add(new DisiWrapper(it));
                mc += it.MatchCost();
            }

            this.approximation = new DisjunctionDISIApproximation(disiQueue);
            this.matchCost = mc;
            this.minShouldMatch = minShouldMatch;
            this.onMatch = onMatch;
            this.proximityQueue = PriorityQueue.UsingComparator(minShouldMatch, Comparator.ComparingInt<IntervalIterator>(it => it.Start()).ThenComparing(Comparator.ComparingInt<IntervalIterator>(it => it.End()).Reversed()));
            this.backgroundQueue = PriorityQueue.UsingComparator(subs.Count, Comparator.ComparingInt<IntervalIterator>(it => it.End()).ThenComparing(Comparator.ComparingInt<IntervalIterator>(it => it.Start()).Reversed()));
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
            return slop;
        }

        public override int NextInterval()
        {
            lead = null;
            // first, find a matching interval beyond the current start
            while (this.proximityQueue.Count() == minShouldMatch && proximityQueue.Top().Start() == start)
            {
                IntervalIterator it = proximityQueue.Pop();
                if (it != null && it.NextInterval() != IntervalIterator.NO_MORE_INTERVALS)
                {
                    backgroundQueue.Add(it);
                    IntervalIterator next = backgroundQueue.Pop();
                    // it's just been added!
                    if (Asserts.Enabled && !(next != null))
                        throw new InvalidOperationException("next!=null");
                    proximityQueue.Add(next);
                    UpdateRightExtreme(next);
                }
            }

            if (this.proximityQueue.Count() < minShouldMatch)
                return start = end = IntervalIterator.NO_MORE_INTERVALS;
            // then, minimize it
            do
            {
                start = proximityQueue.Top().Start();
                end = queueEnd;
                slop = Width();
                foreach (IntervalIterator it in proximityQueue)
                {
                    slop -= it.Width();
                }

                // there is no limit on gaps, so every candidate is accepted
                onMatch(slop);

                if (proximityQueue.Top().End() == end)
                {
                    return start;
                }

                lead = proximityQueue.Pop();
                if (lead != null)
                {
                    if (lead.NextInterval() != NO_MORE_INTERVALS)
                    {
                        backgroundQueue.Add(lead);
                    }

                    IntervalIterator next = backgroundQueue.Pop();
                    if (next != null)
                    {
                        proximityQueue.Add(next);
                        UpdateRightExtreme(next);
                    }
                }
            }
            while (this.proximityQueue.Count() == minShouldMatch && end == queueEnd);
            return start;
        }

        internal virtual ICollection<IntervalIterator> GetCurrentIterators()
        {
            currentIterators.Clear();
            if (lead != null)
            {
                currentIterators.Add(lead);
            }

            foreach (IntervalIterator it in this.proximityQueue)
            {
                if (it.End() <= end)
                {
                    currentIterators.Add(it);
                }
            }

            return currentIterators;
        }

        private void Reset()
        {
            this.proximityQueue.Clear();
            this.backgroundQueue.Clear();
            // First we populate the background queue
            for (DisiWrapper dw = disiQueue.TopList(); dw != null; dw = dw.next)
            {
                if (dw.intervals.NextInterval() != NO_MORE_INTERVALS)
                {
                    this.backgroundQueue.Add(dw.intervals);
                }
            }

            // Then we pop the first minShouldMatch entries and add them to the proximity queue
            this.queueEnd = -1;
            for (int i = 0; i < minShouldMatch; i++)
            {
                IntervalIterator it = this.backgroundQueue.Pop();
                if (it == null)
                {
                    break;
                }

                this.proximityQueue.Add(it);
                UpdateRightExtreme(it);
            }

            start = end = -1;
        }

        private void UpdateRightExtreme(IntervalIterator it)
        {
            int itEnd = it.End();
            if (itEnd > queueEnd)
            {
                queueEnd = itEnd;
            }
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        public override int DocID()
        {
            return approximation.DocID();
        }

        public override int NextDoc()
        {
            int doc = approximation.NextDoc();
            Reset();
            return doc;
        }

        public override int Advance(int target)
        {
            int doc = approximation.Advance(target);
            Reset();
            return doc;
        }

        public override long Cost()
        {
            return approximation.Cost();
        }

        private readonly MinimumShouldMatchIntervalsSource pclass;
    }

    internal class MinimumMatchesIterator : IntervalMatchesIterator
    {
        internal bool cached = true;
        internal readonly MinimumShouldMatchIntervalIterator iterator;
        internal readonly Dictionary<IntervalIterator, CachingMatchesIterator> lookup;
        internal MinimumMatchesIterator(MinimumShouldMatchIntervalIterator iterator, Dictionary<IntervalIterator, CachingMatchesIterator> lookup)
        {
            this.iterator = iterator;
            this.lookup = lookup;
        }

        public virtual bool Next()
        {
            if (cached)
            {
                cached = false;
                return true;
            }

            return iterator.NextInterval() != IntervalIterator.NO_MORE_INTERVALS;
        }

        public virtual int StartPosition()
        {
            return iterator.Start();
        }

        public virtual int EndPosition()
        {
            return iterator.End();
        }

        public virtual int StartOffset()
        {
            int start = int.MaxValue;
            foreach (IntervalIterator it in iterator.GetCurrentIterators())
            {
                CachingMatchesIterator cms = lookup[it];
                start = Math.Min(start, cms.StartOffset());
            }

            return start;
        }

        public virtual int EndOffset()
        {
            int end = 0;
            foreach (IntervalIterator it in iterator.GetCurrentIterators())
            {
                CachingMatchesIterator cms = lookup[it];
                end = Math.Max(end, cms.EndOffset());
            }

            return end;
        }

        public virtual int Gaps()
        {
            return iterator.Gaps();
        }

        public virtual int Width()
        {
            return iterator.Width();
        }

        public virtual MatchesIterator GetSubMatches()
        {
            IList<MatchesIterator> mis = new List<MatchesIterator>();
            foreach (IntervalIterator it in iterator.GetCurrentIterators())
            {
                CachingMatchesIterator cms = lookup[it];
                MatchesIterator mi = cms.GetSubMatches();
                mis.Add(mi == null ? cms : mi);
            }

            return MatchesUtils.Disjunction(mis);
        }

        public virtual Query GetQuery()
        {
            return null;
        }
    }
}
