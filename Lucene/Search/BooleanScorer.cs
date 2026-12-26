using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <see cref="BulkScorer"/> that is used for pure disjunctions and disjunctions that have low values of
/// <see cref="Lucene.Search.BooleanQuery.Builder.SetMinimumNumberShouldMatch(int)"/> and dense clauses. This scorer
/// scores documents by batches of 4,096 docs.
/// </summary>
internal sealed class BooleanScorer : BulkScorer
{
    internal static readonly int Shift = 12;
    internal static readonly int Size = 1 << Shift;
    internal static readonly int Mask = Size - 1;
    internal class Bucket
    {
        internal double score;
        internal int freq;
    }

    // One bucket per doc ID in the window, non-null if scores are needed or if frequencies need to be
    // counted
    internal readonly Bucket[] buckets;
    private bool windowEnded; // the collector wants no more documents
    internal readonly FixedBitSet matching = new FixedBitSet(Size);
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
            buckets = new Bucket[Size];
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
        this.head = PriorityQueue<DisiWrapper>.UsingLessThan<DisiWrapper>(scorers.Count - minShouldMatch + 1, (a, b) => a.Doc < b.Doc);
        this.tail = PriorityQueue<DisiWrapper>.UsingLessThan<DisiWrapper>(minShouldMatch - 1, (a, b) => a.Cost < b.Cost);
        this.minShouldMatch = minShouldMatch;
        this.needsScores = needsScores;
        LongArrayList costs = new LongArrayList(scorers.Count);
        foreach (Scorer scorer in scorers)
        {
            DisiWrapper w = new DisiWrapper(scorer, false);
            costs.Add(w.Cost);
            DisiWrapper evicted = tail.InsertWithOverflow(w);
            if (evicted != null)
            {
                head.Add(evicted);
            }
        }

        this.cost = ScorerUtil.CostWithMinShouldMatch(costs.Stream(), costs.Count(), minShouldMatch);
    }

    public override long Cost => cost;

    private void ScoreWindowIntoBitSetAndReplay(ILeafCollector collector, IBits acceptDocs, int @base, int min, int max, DisiWrapper[] scorers, int numScorers)
    {
        for (int i = 0; i < numScorers; ++i)
        {
            DisiWrapper w = scorers[i];
            if (Asserts.Enabled && !(w.Doc < max))
                throw new InvalidOperationException("w.doc<max");
            DocIdSetIterator it = w.Iterator;
            if (w.Doc < min)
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
                for (w.Scorer.NextDocsAndScores(max, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.Size > 0; w.Scorer.NextDocsAndScores(max, acceptDocs, docAndScoreBuffer))
                {
                    for (int index = 0; index < docAndScoreBuffer.Size; ++index)
                    {
                        int doc = docAndScoreBuffer.Docs[index];
                        float score = docAndScoreBuffer.Features[index];
                        int d = doc & Mask;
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
                for (int doc = it.DocID; doc < max; doc = it.NextDoc())
                {
                    if (acceptDocs == null || acceptDocs[doc])
                    {
                        int d = doc & Mask;
                        matching.Set(d);
                        Bucket bucket = buckets[d];
                        bucket.freq++;
                    }
                }
            }

            w.Doc = it.DocID;
        }

        if (buckets == null)
        {
            if (acceptDocs != null)
            {
                // In this case, live docs have not been applied yet.
                acceptDocs.ApplyMask(matching, @base);
            }

            IEndingCollector ending = IEndingCollector.Ask(collector);
            collector.Collect(new BitSetDocIdStream(matching, @base));
            if (ending != null)
            {
                ending.CallerAsks = false;
                windowEnded = ending.HasEnded;
            }
        }
        else
        {
            FixedBitSet matching = this.matching;
            Bucket[] buckets = this.buckets;
            long[] bitArray = matching.Bits;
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
                        score.score = (float)bucket.score;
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
        if (Asserts.Enabled && !(this.tail.Count == minShouldMatch - 1))
            throw new InvalidOperationException("tail.Count==minShouldMatch-1");
        PriorityQueue<DisiWrapper> head = this.head;
        PriorityQueue<DisiWrapper> tail = this.tail;
        DisiWrapper headTop = head.Top;
        DisiWrapper tailTop = tail.Top;
        while (headTop.Doc < min)
        {
            if (tailTop == null || headTop.Cost <= tailTop.Cost)
            {
                headTop.Doc = headTop.Iterator.Advance(min);
                headTop = head.UpdateTop();
            }
            else
            {
                // swap the top of head and tail
                DisiWrapper previousHeadTop = headTop;
                tailTop.Doc = tailTop.Iterator.Advance(min);
                headTop = head.UpdateTop(tailTop);
                tailTop = tail.UpdateTop(previousHeadTop);
            }
        }

        return headTop;
    }

    private void ScoreWindowMultipleScorers(ILeafCollector collector, IBits acceptDocs, int windowBase, int windowMin, int windowMax, int maxFreq)
    {
        while (maxFreq < minShouldMatch && maxFreq + tail.Count >= minShouldMatch)
        {
            // a match is still possible
            DisiWrapper candidate = tail.Pop();
            if (candidate.Doc < windowMin)
            {
                candidate.Doc = candidate.Iterator.Advance(windowMin);
            }

            if (candidate.Doc < windowMax)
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

    private void ScoreWindowSingleScorer(DisiWrapper w, ILeafCollector collector, IBits acceptDocs, int windowMin, int windowMax, int max)
    {
        if (Asserts.Enabled && !(tail.Count == 0))
            throw new InvalidOperationException("tail.Count==0");
        int nextWindowBase = head.Top.Doc & ~Mask;
        int end = Math.Max(windowMax, Math.Min(max, nextWindowBase));
        DocIdSetIterator it = w.Iterator;
        int doc = w.Doc;
        if (doc < windowMin)
        {
            doc = it.Advance(windowMin);
        }

        collector.SetScorer(w.Scorer);
        for (; doc < end; doc = it.NextDoc())
        {
            if (acceptDocs == null || acceptDocs[doc])
            {
                collector.Collect(doc);
            }
        }

        w.Doc = doc;
        // reset the scorer that should be used for the general case
        collector.SetScorer(score);
    }

    private DisiWrapper ScoreWindow(DisiWrapper top, ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        // find the window that the next match belongs to
        int windowBase = top.Doc & ~Mask;
        int windowMin = Math.Max(min, windowBase);
        int windowMax = Math.Min(max, windowBase + Size);
        // Fill 'leads' with all scorers from 'head' that are in the right window
        leads[0] = head.Pop();
        int maxFreq = 1;
        while (head.Count > 0 && head.Top.Doc < windowMax)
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
            return head.Top;
        }
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        collector.SetScorer(score);
        DisiWrapper top = Advance(min);
        while (top.Doc < max)
        {
            top = ScoreWindow(top, collector, acceptDocs, min, max);
            if (windowEnded)
            {
                return DocIdSetIterator.NoMoreDocs;
            }
        }

        return top.Doc;
    }
}
