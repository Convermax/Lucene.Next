using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Intervals;

internal class DisjunctionIntervalsSource : IntervalsSource
{
    internal readonly ICollection<IntervalsSource> subSources;
    internal readonly bool pullUpDisjunctions;
    internal static IntervalsSource Create(ICollection<IntervalsSource> subSources, bool pullUpDisjunctions)
    {
        subSources = Simplify(subSources);
        if (subSources.Count == 1)
        {
            return subSources.GetEnumerator().Next();
        }

        return new DisjunctionIntervalsSource(subSources, pullUpDisjunctions);
    }

    private DisjunctionIntervalsSource(ICollection<IntervalsSource> subSources, bool pullUpDisjunctions)
    {
        this.subSources = Simplify(subSources);
        this.pullUpDisjunctions = pullUpDisjunctions;
    }

    private static ICollection<IntervalsSource> Simplify(ICollection<IntervalsSource> sources)
    {
        HashSet<IntervalsSource> simplified = new HashSet<IntervalsSource>();
        foreach (IntervalsSource source in sources)
        {
            if (source is DisjunctionIntervalsSource nested && nested.pullUpDisjunctions)
            {
                simplified.AddAll(nested.subSources);
            }
            else
            {
                simplified.Add(source);
            }
        }

        return simplified;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IList<IntervalIterator> subIterators = new List<IntervalIterator>();
        foreach (IntervalsSource subSource in subSources)
        {
            IntervalIterator it = subSource.Intervals(field, ctx);
            if (it != null)
            {
                subIterators.Add(it);
            }
        }

        if (subIterators.IsEmpty())
        {
            return null;
        }

        return new DisjunctionIntervalIterator(subIterators);
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IList<IIntervalMatchesIterator> subMatches = new List<IIntervalMatchesIterator>();
        foreach (IntervalsSource subSource in subSources)
        {
            IIntervalMatchesIterator mi = subSource.Matches(field, ctx, doc);
            if (mi != null)
            {
                subMatches.Add(mi);
            }
        }

        if (subMatches.IsEmpty())
        {
            return null;
        }

        DisjunctionIntervalIterator it = new DisjunctionIntervalIterator(subMatches.Stream().Map((m) => IntervalMatches.WrapMatches(m, doc)).ToList());
        if (it.Advance(doc) != doc)
        {
            return null;
        }

        return new DisjunctionMatchesIterator(it, subMatches);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        DisjunctionIntervalsSource that = (DisjunctionIntervalsSource)o;
        return Objects.Equals(subSources, that.subSources);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(subSources);
    }

    public override string ToString()
    {
        return subSources.Stream().Map(v => v.ToString()).Sorted().Collect(Collectors.Joining(",", "or(", ")"));
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        Query parent = new IntervalQuery(field, this);
        QueryVisitor v = visitor.GetSubVisitor(Occur.Should, parent);
        foreach (IntervalsSource source in subSources)
        {
            source.Visit(field, v);
        }
    }

    public override int MinExtent()
    {
        int minExtent = int.MaxValue;
        foreach (IntervalsSource subSource in subSources)
        {
            minExtent = Math.Min(minExtent, subSource.MinExtent());
        }

        return minExtent;
    }

    public override int MaxExtent()
    {
        int maxExtent = 0;
        foreach (IntervalsSource subSource in subSources)
        {
            maxExtent = Math.Max(maxExtent, subSource.MaxExtent());
        }

        return maxExtent;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        if (pullUpDisjunctions == false)
        {
            return Collections.SingletonList<IntervalsSource>(this);
        }

        // the sub-sources may themselves group disjunctions in a way the caller cannot accept
        IList<IntervalsSource> pulledUp = new List<IntervalsSource>();
        foreach (IntervalsSource subSource in subSources)
        {
            pulledUp.AddAll(subSource.PullUpDisjunctions(maxGaps));
        }

        return pulledUp;
    }

    internal class DisjunctionIntervalIterator : IntervalIterator
    {
        internal readonly DocIdSetIterator approximation;
        internal readonly PriorityQueue<IntervalIterator> intervalQueue;
        internal readonly DisiPriorityQueue disiQueue;
        internal readonly IList<IntervalIterator> iterators;
        internal readonly float matchCost;
        internal IntervalIterator current = DisjunctionIntervalsSource.Empty;
        internal DisjunctionIntervalIterator(IList<IntervalIterator> iterators)
        {
            this.disiQueue = new DisiPriorityQueue(iterators.Count);
            foreach (IntervalIterator it in iterators)
            {
                disiQueue.Add(new DisiWrapper(it));
            }

            this.approximation = new DisjunctionDISIApproximation(disiQueue);
            this.iterators = iterators;
            this.intervalQueue = PriorityQueue.UsingComparator(iterators.Count, Comparator.ComparingInt<IntervalIterator>(it => it.End()).ThenComparing(Comparator.ComparingInt<IntervalIterator>(it => it.Start()).Reversed()));
            float costsum = 0;
            foreach (IntervalIterator it in iterators)
            {
                costsum += it.Cost();
            }

            this.matchCost = costsum;
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        public override int Start()
        {
            return current.Start();
        }

        public override int End()
        {
            return current.End();
        }

        public override int Gaps()
        {
            return current.Gaps();
        }

        private void Reset()
        {
            intervalQueue.Clear();
            for (DisiWrapper dw = disiQueue.TopList(); dw != null; dw = dw.next)
            {
                dw.intervals.NextInterval();
                intervalQueue.Add(dw.intervals);
            }

            current = DisjunctionIntervalsSource.Empty;
        }

        internal virtual int CurrentOrd()
        {
            if (Asserts.Enabled && !(current != DisjunctionIntervalsSource.Empty && current != Exhausted))
                throw new InvalidOperationException("current!=EMPTY&&current!=EXHAUSTED");
            for (int i = 0; i < iterators.Count; i++)
            {
                if (iterators[i] == current)
                {
                    return i;
                }
            }

            throw new InvalidOperationException();
        }

        public override int NextInterval()
        {
            if (current == DisjunctionIntervalsSource.Empty || current == Exhausted)
            {
                if (intervalQueue.Count() > 0)
                {
                    current = intervalQueue.Top();
                }

                return current.Start();
            }

            int start = current.Start(), end = current.End();
            while (intervalQueue.Count() > 0 && Contains(intervalQueue.Top(), start, end))
            {
                IntervalIterator it = intervalQueue.Pop();
                if (it != null && it.NextInterval() != NoMoreIntervals)
                {
                    intervalQueue.Add(it);
                }
            }

            if (intervalQueue.Count() == 0)
            {
                current = Exhausted;
                return NoMoreIntervals;
            }

            current = intervalQueue.Top();
            return current.Start();
        }

        private bool Contains(IntervalIterator it, int start, int end)
        {
            return start >= it.Start() && start <= it.End() && end >= it.Start() && end <= it.End();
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
    }

    private static readonly IntervalIterator Empty = new AnonymousIntervalIterator();
    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        public override int DocID()
        {
            throw new NotSupportedException();
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override int Start()
        {
            return -1;
        }

        public override int End()
        {
            return -1;
        }

        public override int Gaps()
        {
            throw new NotSupportedException();
        }

        public override int NextInterval()
        {
            return NoMoreIntervals;
        }

        public override float MatchCost()
        {
            return 0;
        }
    }

    private static readonly IntervalIterator Exhausted = new AnonymousIntervalIterator1();
    private sealed class AnonymousIntervalIterator1 : IntervalIterator
    {
        public override int DocID()
        {
            throw new NotSupportedException();
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override int Start()
        {
            return NoMoreIntervals;
        }

        public override int End()
        {
            return NoMoreIntervals;
        }

        public override int Gaps()
        {
            throw new NotSupportedException();
        }

        public override int NextInterval()
        {
            return NoMoreIntervals;
        }

        public override float MatchCost()
        {
            return 0;
        }
    }

    private record DisjunctionMatchesIterator(DisjunctionIntervalIterator it, IList<IIntervalMatchesIterator> subs) : IIntervalMatchesIterator
    {
        public virtual bool Next()
        {
            return it.NextInterval() != IntervalIterator.NoMoreIntervals;
        }

        public virtual int StartPosition()
        {
            return it.Start();
        }

        public virtual int EndPosition()
        {
            return it.End();
        }

        public virtual int StartOffset()
        {
            int ord = it.CurrentOrd();
            return subs[ord].StartOffset();
        }

        public virtual int EndOffset()
        {
            int ord = it.CurrentOrd();
            return subs[ord].EndOffset();
        }

        public virtual IMatchesIterator GetSubMatches()
        {
            int ord = it.CurrentOrd();
            return subs[ord].GetSubMatches();
        }

        public virtual Query GetQuery()
        {
            int ord = it.CurrentOrd();
            return subs[ord].GetQuery();
        }

        public virtual int Gaps()
        {
            return it.Gaps();
        }

        public virtual int Width()
        {
            return it.Width();
        }
    }
}
