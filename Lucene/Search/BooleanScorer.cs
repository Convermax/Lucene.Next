using Lucene.Internal.Hppc;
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

namespace Lucene.Search;
internal sealed class BooleanScorer : BulkScorer
{
    internal static readonly int SHIFT = 12;
    internal static readonly int SIZE = 1 << SHIFT;
    internal static readonly int MASK = SIZE - 1;
    internal class Bucket
    {
        internal double score;
        internal int freq;
    }

    // One bucket per doc ID in the window, non-null if scores are needed or if frequencies need to be
    // counted
    internal readonly Bucket[] buckets;
    internal readonly FixedBitSet matching = new FixedBitSet(SIZE);
    internal readonly DisiWrapper[] leads;
    internal readonly PriorityQueue<DisiWrapper> head;
    internal readonly PriorityQueue<DisiWrapper> tail;
    internal readonly SimpleScorable score = new SimpleScorable();
    internal readonly int minShouldMatch;
    internal readonly long cost;
    internal readonly bool needsScores;
    private readonly DocAndFloatFeatureBuffer docAndScoreBuffer = new DocAndFloatFeatureBuffer();
    internal BooleanScorer(ICollection<Scorer> scorers, int minShouldMatch, bool needsScores)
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

        this.leads = new DisiWrapper[scorers.Count];
        this.head = PriorityQueue<DisiWrapper>.UsingLessThan<DisiWrapper>(scorers.Count - minShouldMatch + 1, (((a, b) => a.doc < b.doc)));
        this.tail = PriorityQueue<DisiWrapper>.UsingLessThan<DisiWrapper>(minShouldMatch - 1,((a, b) => a.cost < b.cost));
        this.minShouldMatch = minShouldMatch;
        this.needsScores = needsScores;
        LongArrayList costs = new LongArrayList(scorers.Count);
        foreach (Scorer scorer in scorers)
        {
            DisiWrapper w = new DisiWrapper(scorer, false);
            costs.Add(w.cost);
            DisiWrapper evicted = tail.InsertWithOverflow(w);
            if (evicted != null)
            {
                head.Add(evicted);
            }
        }

        this.cost = ScorerUtil.CostWithMinShouldMatch(costs.Stream(), costs.Count(), minShouldMatch);
    }

    public override long Cost()
    {
        return cost;
    }

    private void ScoreWindowIntoBitSetAndReplay(LeafCollector collector, Bits acceptDocs, int @base, int min, int max, DisiWrapper[] scorers, int numScorers)
    {
        for (int i = 0; i < numScorers; ++i)
        {
            DisiWrapper w = scorers[i];
            if (Asserts.Enabled && !(w.doc < max))
                throw new InvalidOperationException("w.doc<max");
            DocIdSetIterator it = w.iterator;
            if (w.doc < min)
            {
                it.Advance(min);
            }

            if (buckets == null)
            {
                // means minShouldMatch=1 and scores are not needed
                // This doesn't apply live docs, so we'll need to apply them later
                it.IntoBitSet(max, matching, @base);
            }
            else if (needsScores)
            {
                for (w.scorer.NextDocsAndScores(max, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.size > 0; w.scorer.NextDocsAndScores(max, acceptDocs, docAndScoreBuffer))
                {
                    for (int index = 0; index < docAndScoreBuffer.size; ++index)
                    {
                        int doc = docAndScoreBuffer.docs[index];
                        float score = docAndScoreBuffer.features[index];
                        int d = doc & MASK;
                        matching.Set(d);
                        Bucket bucket = buckets[d];
                        bucket.freq++;
                        bucket.score += score;
                    }
                }
            }
            else
            {
                // Scores are not needed but we need to keep track of freqs to know which hits match
                if (Asserts.Enabled && !(minShouldMatch > 1))
                    throw new InvalidOperationException("minShouldMatch>1");
                for (int doc = it.DocID(); doc < max; doc = it.NextDoc())
                {
                    if (acceptDocs == null || acceptDocs[doc])
                    {
                        int d = doc & MASK;
                        matching.Set(d);
                        Bucket bucket = buckets[d];
                        bucket.freq++;
                    }
                }
            }

            w.doc = it.DocID();
        }

        if (buckets == null)
        {
            if (acceptDocs != null)
            {
                // In this case, live docs have not been applied yet.
                acceptDocs.ApplyMask(matching, @base);
            }

            collector.Collect(new BitSetDocIdStream(matching, @base));
        }
        else
        {
            FixedBitSet matching = this.matching;
            Bucket[] buckets = this.buckets;
            long[] bitArray = matching.GetBits();
            for (int idx = 0; idx < bitArray.Length; idx++)
            {
                long bits = bitArray[idx];
                while (bits != 0L)
                {
                    int ntz = LongUtils.NumberOfTrailingZeros(bits);
                    int indexInWindow = (idx << 6) | ntz;
                    Bucket bucket = buckets[indexInWindow];
                    if (bucket.freq >= minShouldMatch)
                    {
                        score.score = (float)(bucket.score);
                        collector.Collect(@base | indexInWindow);
                    }

                    bucket.freq = 0;
                    bucket.score = 0;
                    bits ^= 1L << ntz;
                }
            }
        }

        matching.Clear();
    }

    private DisiWrapper Advance(int min)
    {
        if (Asserts.Enabled && !(this.tail.Size() == minShouldMatch - 1))
            throw new InvalidOperationException("tail.Count==minShouldMatch-1");
        PriorityQueue<DisiWrapper> head = this.head;
        PriorityQueue<DisiWrapper> tail = this.tail;
        DisiWrapper headTop = head.Top();
        DisiWrapper tailTop = tail.Top();
        while (headTop.doc < min)
        {
            if (tailTop == null || headTop.cost <= tailTop.cost)
            {
                headTop.doc = headTop.iterator.Advance(min);
                headTop = head.UpdateTop();
            }
            else
            {
                // swap the top of head and tail
                DisiWrapper previousHeadTop = headTop;
                tailTop.doc = tailTop.iterator.Advance(min);
                headTop = head.UpdateTop(tailTop);
                tailTop = tail.UpdateTop(previousHeadTop);
            }
        }

        return headTop;
    }

    private void ScoreWindowMultipleScorers(LeafCollector collector, Bits acceptDocs, int windowBase, int windowMin, int windowMax, int maxFreq)
    {
        while (maxFreq < minShouldMatch && maxFreq + tail.Size() >= minShouldMatch)
        {
            // a match is still possible
            DisiWrapper candidate = tail.Pop();
            if (candidate.doc < windowMin)
            {
                candidate.doc = candidate.iterator.Advance(windowMin);
            }

            if (candidate.doc < windowMax)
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
            foreach (DisiWrapper disiWrapper in tail)
            {
                leads[maxFreq++] = disiWrapper;
            }

            tail.Clear();
            ScoreWindowIntoBitSetAndReplay(collector, acceptDocs, windowBase, windowMin, windowMax, leads, maxFreq);
        }

        // Push back scorers into head and tail
        for (int i = 0; i < maxFreq; ++i)
        {
            DisiWrapper evicted = head.InsertWithOverflow(leads[i]);
            if (evicted != null)
            {
                tail.Add(evicted);
            }
        }
    }

    private void ScoreWindowSingleScorer(DisiWrapper w, LeafCollector collector, Bits acceptDocs, int windowMin, int windowMax, int max)
    {
        if (Asserts.Enabled && !(tail.Size() == 0))
            throw new InvalidOperationException("tail.Count==0");
        int nextWindowBase = head.Top().doc & ~MASK;
        int end = Math.Max(windowMax, Math.Min(max, nextWindowBase));
        DocIdSetIterator it = w.iterator;
        int doc = w.doc;
        if (doc < windowMin)
        {
            doc = it.Advance(windowMin);
        }

        collector.SetScorer(w.scorer);
        for (; doc < end; doc = it.NextDoc())
        {
            if (acceptDocs == null || acceptDocs[doc])
            {
                collector.Collect(doc);
            }
        }

        w.doc = doc;
        // reset the scorer that should be used for the general case
        collector.SetScorer(score);
    }

    private DisiWrapper ScoreWindow(DisiWrapper top, LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        // find the window that the next match belongs to
        int windowBase = top.doc & ~MASK;
        int windowMin = Math.Max(min, windowBase);
        int windowMax = Math.Min(max, windowBase + SIZE);
        // Fill 'leads' with all scorers from 'head' that are in the right window
        leads[0] = head.Pop();
        int maxFreq = 1;
        while (head.Size() > 0 && head.Top().doc < windowMax)
        {
            leads[maxFreq++] = head.Pop();
        }

        if (minShouldMatch == 1 && maxFreq == 1)
        {
            // special case: only one scorer can match in the current window,
            // we can collect directly
            DisiWrapper bulkScorer = leads[0];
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
        DisiWrapper top = Advance(min);
        while (top.doc < max)
        {
            top = ScoreWindow(top, collector, acceptDocs, min, max);
        }

        return top.doc;
    }
}
