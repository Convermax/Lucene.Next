using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
internal sealed class BooleanScorer : BulkScorer
{
    internal static readonly int SHIFT = 12;
    internal static readonly int SIZE = 1 << SHIFT;
    internal static readonly int MASK = SIZE - 1;
    internal static readonly int SET_SIZE = 1 << (SHIFT - 6);
    internal static readonly int SET_MASK = SET_SIZE - 1;
    internal class Bucket
    {
        internal double score;
        internal int freq;
    }

    private class BulkScorerAndDoc
    {
        internal readonly BulkScorer scorer;
        internal readonly long cost;
        internal int next;
        internal BulkScorerAndDoc(BulkScorer scorer)
        {
            this.scorer = scorer;
            this.cost = scorer.Cost();
            this.next = -1;
        }

        internal virtual void Advance(int min)
        {
            Score(this.pclass.orCollector, null, min, min);
        }

        internal virtual void Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            next = scorer.Score(collector, acceptDocs, min, max);
        }

        private readonly BooleanScorer pclass;
    }

    // See WANDScorer for an explanation
    private static long Cost(Collection<BulkScorer> scorers, int minShouldMatch)
    {
        PriorityQueue<BulkScorer> pq = new AnonymousPriorityQueue(scorers.Count - minShouldMatch + 1);
        foreach (BulkScorer scorer in scorers)
        {
            pq.InsertWithOverflow(scorer);
        }

        long cost = 0;
        for (BulkScorer scorer = pq.Pop(); scorer != null; scorer = pq.Pop())
        {
            cost += scorer.Cost();
        }

        return cost;
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue<BulkScorer>
    {
        protected override bool LessThan(BulkScorer a, BulkScorer b)
        {
            return a.Cost() > b.Cost();
        }
    }

    internal sealed class HeadPriorityQueue : PriorityQueue<BulkScorerAndDoc>
    {
        public HeadPriorityQueue(int maxSize) : base(maxSize)
        {
        }

        protected override bool LessThan(BulkScorerAndDoc a, BulkScorerAndDoc b)
        {
            return a.next < b.next;
        }
    }

    internal sealed class TailPriorityQueue : PriorityQueue<BulkScorerAndDoc>
    {
        public TailPriorityQueue(int maxSize) : base(maxSize)
        {
        }

        protected override bool LessThan(BulkScorerAndDoc a, BulkScorerAndDoc b)
        {
            return a.cost < b.cost;
        }

        public BulkScorerAndDoc Get(int i)
        {
            Objects.CheckIndex(i, Size());
            return (BulkScorerAndDoc)(GetHeapArray()[1 + i]);
        }

        public Org.Apache.Lucene.Search.BooleanScorer.BulkScorerAndDoc this[int i]
        {
            get
            {
                return Get(i);
            }
        }
    }

    // One bucket per doc ID in the window, non-null if scores are needed or if frequencies need to be
    // counted
    internal readonly Bucket[] buckets;
    // This is basically an inlined FixedBitSet... seems to help with bound checks
    internal readonly long[] matching = new long[SET_SIZE];
    internal readonly BulkScorerAndDoc[] leads;
    internal readonly HeadPriorityQueue head;
    internal readonly TailPriorityQueue tail;
    internal readonly Score score = new Score();
    internal readonly int minShouldMatch;
    internal readonly long cost;
    internal readonly bool needsScores;
    internal sealed class OrCollector : LeafCollector
    {
        internal Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            int i = doc & MASK;
            int idx = i >>> 6;
            this.pclass.matching[idx] |= 1L << i;
            if (this.pclass.buckets != null)
            {
                Bucket bucket = this.pclass.buckets[i];
                bucket.freq++;
                if (this.pclass.needsScores)
                {
                    bucket.score += scorer.Score();
                }
            }
        }

        private readonly BooleanScorer pclass;
    }

    internal readonly OrCollector orCollector = new OrCollector();
    internal sealed class DocIdStreamView : DocIdStream
    {
        internal int @base;
        public override void ForEach(CheckedIntConsumer<System.IO.IOException> consumer)
        {
            long[] matching = this.matching;
            Bucket[] buckets = this.buckets;
            int @base = this.@base;
            for (int idx = 0; idx < matching.Length; idx++)
            {
                long bits = matching[idx];
                while (bits != 0L)
                {
                    int ntz = Long.NumberOfTrailingZeros(bits);
                    if (buckets != null)
                    {
                        int indexInWindow = (idx << 6) | ntz;
                        Bucket bucket = buckets[indexInWindow];
                        if (bucket.freq >= this.pclass.minShouldMatch)
                        {
                            this.pclass.score.score = (float)(bucket.score);
                            consumer.Accept(@base | indexInWindow);
                        }

                        bucket.freq = 0;
                        bucket.score = 0;
                    }
                    else
                    {
                        consumer.Accept(@base | (idx << 6) | ntz);
                    }

                    bits ^= 1L << ntz;
                }
            }
        }

        public override int Count()
        {
            if (this.pclass.minShouldMatch > 1)
            {
                // We can't just count bits in that case
                return base.Count();
            }

            int count = 0;
            foreach (long l in this.pclass.matching)
            {
                count += Long.BitCount(l);
            }

            return count;
        }

        private readonly BooleanScorer pclass;
    }

    private readonly DocIdStreamView docIdStreamView = new DocIdStreamView();
    internal BooleanScorer(Collection<BulkScorer> scorers, int minShouldMatch, bool needsScores)
    {
        if (minShouldMatch < 1 || minShouldMatch > scorers.Count)
        {
            throw new ArgumentException("minShouldMatch should be within 1..num_scorers. Got " + minShouldMatch);
        }

        if (scorers.Count <= 1)
        {
            throw new ArgumentException("This scorer can only be used with two scorers or more, got " + scorers.Count);
        }

        if (needsScores || minShouldMatch > 1)
        {
            buckets = new Bucket[SIZE];
            for (int i = 0; i < buckets.Length; i++)
            {
                buckets[i] = new Bucket();
            }
        }
        else
        {
            buckets = null;
        }

        this.leads = new BulkScorerAndDoc[scorers.Count];
        this.head = new HeadPriorityQueue(scorers.Count - minShouldMatch + 1);
        this.tail = new TailPriorityQueue(minShouldMatch - 1);
        this.minShouldMatch = minShouldMatch;
        this.needsScores = needsScores;
        foreach (BulkScorer scorer in scorers)
        {
            BulkScorerAndDoc evicted = tail.InsertWithOverflow(new BulkScorerAndDoc(scorer));
            if (evicted != null)
            {
                head.Add(evicted);
            }
        }

        this.cost = Cost(scorers, minShouldMatch);
    }

    public override long Cost()
    {
        return cost;
    }

    private void ScoreWindowIntoBitSetAndReplay(LeafCollector collector, Bits acceptDocs, int @base, int min, int max, BulkScorerAndDoc[] scorers, int numScorers)
    {
        for (int i = 0; i < numScorers; ++i)
        {
            BulkScorerAndDoc scorer = scorers[i];
            if (!(scorer.next < max))
                Debug.Fail("scorer.next<max");
            scorer.Score(orCollector, acceptDocs, min, max);
        }

        docIdStreamView.@base = @base;
        collector.Collect(docIdStreamView);
        DummyArrays.Fill(matching, 0L);
    }

    private BulkScorerAndDoc Advance(int min)
    {
        if (!(tail.Count() == minShouldMatch - 1))
            Debug.Fail("tail.Count==minShouldMatch-1");
        HeadPriorityQueue head = this.head;
        TailPriorityQueue tail = this.tail;
        BulkScorerAndDoc headTop = head.Top();
        BulkScorerAndDoc tailTop = tail.Top();
        while (headTop.next < min)
        {
            if (tailTop == null || headTop.cost <= tailTop.cost)
            {
                headTop.Advance(min);
                headTop = head.UpdateTop();
            }
            else
            {
                // swap the top of head and tail
                BulkScorerAndDoc previousHeadTop = headTop;
                tailTop.Advance(min);
                headTop = head.UpdateTop(tailTop);
                tailTop = tail.UpdateTop(previousHeadTop);
            }
        }

        return headTop;
    }

    private void ScoreWindowMultipleScorers(LeafCollector collector, Bits acceptDocs, int windowBase, int windowMin, int windowMax, int maxFreq)
    {
        while (maxFreq < minShouldMatch && maxFreq + tail.Count() >= minShouldMatch)
        {
            // a match is still possible
            BulkScorerAndDoc candidate = tail.Pop();
            candidate.Advance(windowMin);
            if (candidate.next < windowMax)
            {
                leads[maxFreq++] = candidate;
            }
            else
            {
                head.Add(candidate);
            }
        }

        if (maxFreq >= minShouldMatch)
        {
            // There might be matches in other scorers from the tail too
            for (int i = 0; i < tail.Count(); ++i)
            {
                leads[maxFreq++] = tail[i];
            }

            tail.Clear();
            ScoreWindowIntoBitSetAndReplay(collector, acceptDocs, windowBase, windowMin, windowMax, leads, maxFreq);
        }

        // Push back scorers into head and tail
        for (int i = 0; i < maxFreq; ++i)
        {
            BulkScorerAndDoc evicted = head.InsertWithOverflow(leads[i]);
            if (evicted != null)
            {
                tail.Add(evicted);
            }
        }
    }

    private void ScoreWindowSingleScorer(BulkScorerAndDoc bulkScorer, LeafCollector collector, Bits acceptDocs, int windowMin, int windowMax, int max)
    {
        if (!(tail.Count() == 0))
            Debug.Fail("tail.Count==0");
        int nextWindowBase = head.Top().next & ~MASK;
        int end = Math.Max(windowMax, Math.Min(max, nextWindowBase));
        bulkScorer.Score(collector, acceptDocs, windowMin, end);
        // reset the scorer that should be used for the general case
        collector.SetScorer(score);
    }

    private BulkScorerAndDoc ScoreWindow(BulkScorerAndDoc top, LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        // find the window that the next match belongs to
        int windowBase = top.next & ~MASK;
        int windowMin = Math.Max(min, windowBase);
        int windowMax = Math.Min(max, windowBase + SIZE);
        // Fill 'leads' with all scorers from 'head' that are in the right window
        leads[0] = head.Pop();
        int maxFreq = 1;
        while (head.Count() > 0 && head.Top().next < windowMax)
        {
            leads[maxFreq++] = head.Pop();
        }

        if (minShouldMatch == 1 && maxFreq == 1)
        {
            // special case: only one scorer can match in the current window,
            // we can collect directly
            BulkScorerAndDoc bulkScorer = leads[0];
            ScoreWindowSingleScorer(bulkScorer, collector, acceptDocs, windowMin, windowMax, max);
            return head.Add(bulkScorer);
        }
        else
        {
            // general case, collect through a bit set first and then replay
            ScoreWindowMultipleScorers(collector, acceptDocs, windowBase, windowMin, windowMax, maxFreq);
            return head.Top();
        }
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(score);
        BulkScorerAndDoc top = Advance(min);
        while (top.next < max)
        {
            top = ScoreWindow(top, collector, acceptDocs, min, max);
        }

        return top.next;
    }
}