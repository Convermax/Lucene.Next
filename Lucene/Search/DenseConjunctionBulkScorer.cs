using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// BulkScorer implementation of <see cref="ConjunctionScorer"/> that is specialized for dense clauses.
/// Whenever sensible, it intersects clauses by loading their matches into a bit set and computing
/// the intersection of clauses by and-ing these bit sets.
/// </summary>
internal sealed class DenseConjunctionBulkScorer : BulkScorer
{
    private record DisiWrapper(DocIdSetIterator Approximation, TwoPhaseIterator TwoPhase)
    {
        internal DisiWrapper(DocIdSetIterator iterator) : this(iterator, null)
        {
        }

        internal DisiWrapper(TwoPhaseIterator twoPhase) : this(twoPhase.approximation, twoPhase)
        {
        }

        internal virtual int DocID => Approximation.DocID;

        internal virtual int DocIDRunEnd
        {
            get
            {
                if (TwoPhase == null)
                {
                    return Approximation.DocIDRunEnd;
                }
                else
                {
                    return TwoPhase.DocIDRunEnd;
                }
            }
        }

        internal virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (TwoPhase == null)
            {
                Approximation.IntoBitSet(upTo, bitSet, offset);
            }
            else
            {
                TwoPhase.IntoBitSet(upTo, bitSet, offset);
            }
        }
    }

    // Use a small-ish window size to make sure that we can take advantage of gaps in the postings of
    // clauses that are not leading iteration.
    internal static readonly int WindowSize = 4096;
    // Only use bit sets to compute the intersection if more than 1/32th of the docs are expected to
    // match. Experiments suggested that values that are a bit higher than this would work better, but
    // we're erring on the conservative side.
    internal static readonly int DensityThresholdInverse = (sizeof(long) * 8) / 2;
    private readonly int maxDoc;
    private readonly List<DisiWrapper> iterators;
    private readonly SimpleScorable scorable;
    private IEndingCollector ending; // null if the collector does not end by itself
    private readonly FixedBitSet windowMatches = new FixedBitSet(WindowSize);
    private readonly FixedBitSet clauseWindowMatches = new FixedBitSet(WindowSize);
    private readonly List<DisiWrapper> windowClauses = new List<DisiWrapper>();
    // Reused by the leap-frog path.
    private readonly List<DocIdSetIterator> windowApproximations = new List<DocIdSetIterator>();
    private readonly List<TwoPhaseIterator> windowTwoPhases = new List<TwoPhaseIterator>();
    internal static DenseConjunctionBulkScorer Of(IList<Scorer> filters, int maxDoc, float constantScore)
    {
        IList<DocIdSetIterator> iterators = new List<DocIdSetIterator>();
        IList<TwoPhaseIterator> twoPhases = new List<TwoPhaseIterator>();
        foreach (Scorer filter in filters)
        {
            TwoPhaseIterator twoPhase = filter.GetTwoPhaseIterator();
            if (twoPhase != null)
            {
                twoPhases.Add(twoPhase);
            }
            else
            {
                iterators.Add(filter.GetIterator());
            }
        }

        return new DenseConjunctionBulkScorer(iterators, twoPhases, maxDoc, constantScore);
    }

    internal DenseConjunctionBulkScorer(IList<DocIdSetIterator> iterators, IList<TwoPhaseIterator> twoPhases, int maxDoc, float constantScore)
    {
        if (iterators.IsEmpty() && twoPhases.IsEmpty())
        {
            throw new ArgumentException("Expected one or more iterators, got 0");
        }

        this.maxDoc = maxDoc;
        this.iterators = new List<DisiWrapper>();
        foreach (DocIdSetIterator iterator in iterators)
        {
            this.iterators.Add(new DisiWrapper(iterator));
        }

        foreach (TwoPhaseIterator twoPhase in twoPhases)
        {
            this.iterators.Add(new DisiWrapper(twoPhase));
        }

        // Plain approximations before two-phase ones, so matches() only runs on docs that already
        // satisfy every approximation; within each group, cheapest approximation first (lead skipping).
        // Two-phase clauses that tie on approximation cost are further ordered by matchCost, so a cheap
        // confirmation (e.g. a doc values range) runs before an expensive one (e.g. a script) even when
        // both report the same approximation cost.
        this.iterators.Sort(Comparator.ComparingInt<DisiWrapper>((w) => w.TwoPhase == null ? 0 : 1).ThenComparingLong<DisiWrapper>((w) => w.Approximation.Cost).ThenComparingDouble<DisiWrapper>((w) => w.TwoPhase == null ? 0 : w.TwoPhase.MatchCost));
        this.scorable = new SimpleScorable();
        scorable.score = constantScore;
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorable);
        List<DisiWrapper> iterators = this.iterators;
        if (collector.GetCompetitiveIterator() != null)
        {
            iterators = new List<DisiWrapper>(iterators);
            iterators.Add(new DisiWrapper(collector.GetCompetitiveIterator()));
        }

        foreach (DisiWrapper w in iterators)
        {
            min = Math.Max(min, w.Approximation.DocID);
        }

        max = Math.Min(max, maxDoc);
        DisiWrapper lead = iterators[0];
        if (lead.DocID < min)
        {
            min = lead.Approximation.Advance(min);
        }

        ending = IEndingCollector.Ask(collector);
        bool ended = false;
        while (min < max && ended == false)
        {
            if (scorable.minCompetitiveScore > scorable.score)
            {
                return DocIdSetIterator.NoMoreDocs;
            }

            min = ScoreWindow(collector, acceptDocs, iterators, min, max);
            ended = HasEnded;
        }

        if (ending != null)
        {
            ending.CallerAsks = false;
            if (ended)
            {
                return DocIdSetIterator.NoMoreDocs;
            }
        }

        if (lead.DocID > max)
        {
            return lead.DocID;
        }
        else if (max >= maxDoc)
        {
            return DocIdSetIterator.NoMoreDocs;
        }
        else
        {
            return max;
        }
    }

    private static int Advance(FixedBitSet set, int i)
    {
        if (i >= WindowSize)
        {
            return DocIdSetIterator.NoMoreDocs;
        }
        else
        {
            return set.NextSetBit(i);
        }
    }

    private int ScoreWindow(ILeafCollector collector, IBits acceptDocs, List<DisiWrapper> iterators, int min, int max)
    {
        // Advance all iterators to the first doc that is greater than or equal to min. This is
        // important as this is the only place where we can take advantage of a large gap between
        // consecutive matches in any clause.
        foreach (DisiWrapper w in iterators)
        {
            if (w.DocID >= min)
            {
                min = w.DocID;
            }
            else
            {
                min = w.Approximation.Advance(min);
            }

            if (min >= max)
            {
                return min;
            }
        }

        // Partition clauses of the conjunction into:
        //  - clauses that don't fully match the first half of the window and get evaluated via
        // #loadIntoBitSet or leaf-frog,
        //  - other clauses that are used to compute the greatest possible window size that they fully
        // match.
        // This logic helps align scoring windows with the natural #docIDRunEnd() boundaries of the
        // data, which helps evaluate fewer clauses per window - without allowing windows to become too
        // small thanks to the WindowSize/2 threshold.
        int minDocIDRunEnd = max;
        int minRunEndThreshold = MathUtil.UnsignedMin(min + WindowSize / 2, max);
        foreach (DisiWrapper w in iterators)
        {
            int docIdRunEnd = w.DocIDRunEnd;
            if (w.DocID > min || docIdRunEnd < minRunEndThreshold)
            {
                windowClauses.Add(w);
            }
            else
            {
                minDocIDRunEnd = Math.Min(minDocIDRunEnd, docIdRunEnd);
            }
        }

        if (acceptDocs == null && windowClauses.IsEmpty())
        {
            // We have a large range of doc IDs that all match.
            collector.CollectRange(min, minDocIDRunEnd);
            return minDocIDRunEnd;
        }

        int bitsetWindowMax = MathUtil.UnsignedMin(minDocIDRunEnd, WindowSize + min);
        // The bit-set path pays a fixed per-window cost (materialize the lead, applyMask, cardinality,
        // BitSetDocIdStream); it wins when most candidates must be tested anyway. But for a sparse
        // window confirmed by a two-phase clause that can be skipped, plain leap-frog -- which only
        // touches surviving docs and never materializes a bit set -- is cheaper.
        //
        // A two-phase clause whose approximation matches every doc (cost >= maxDoc, e.g. a skip-indexed
        // doc-values range, whose block iterator reports NoMoreDocs) cannot be skipped and stays on
        // the bit-set path for its vectorized intoBitSet. A selective approximation (cost < maxDoc,
        // e.g. a phrase) can be skipped, so a sparse window is cheaper via leap-frog.
        bool skippableTwoPhase = false;
        foreach (DisiWrapper w in windowClauses)
        {
            if (w.TwoPhase != null && w.Approximation.Cost < maxDoc)
            {
                skippableTwoPhase = true;
                break;
            }
        }

        // "sparse" means the lead clause's cost estimates it matches at most 1/4 of the document
        // space -- cheap enough that leap-frog's per-survivor confirmation beats materializing a bit
        // set for the whole window.
        bool sparse = windowClauses.IsEmpty() == false && windowClauses[0].Approximation.Cost <= (long)maxDoc / 4;
        if (skippableTwoPhase && sparse)
        {
            foreach (DisiWrapper w in windowClauses)
            {
                windowApproximations.Add(w.Approximation);
                if (w.TwoPhase != null)
                {
                    windowTwoPhases.Add(w.TwoPhase);
                }
            }

            windowTwoPhases.Sort(Comparator.ComparingDouble<TwoPhaseIterator>(v => v.MatchCost));
            ScoreWindowUsingLeapFrog(collector, acceptDocs, windowApproximations, windowTwoPhases, min, bitsetWindowMax);
            windowApproximations.Clear();
            windowTwoPhases.Clear();
        }
        else
        {
            ScoreWindowUsingBitSet(collector, acceptDocs, windowClauses, min, bitsetWindowMax);
        }

        windowClauses.Clear();
        return bitsetWindowMax;
    }

    private void ScoreWindowUsingBitSet(ILeafCollector collector, IBits acceptDocs, List<DisiWrapper> iterators, int windowBase, int windowMax)
    {
        if (Asserts.Enabled && !(windowMax > windowBase))
            throw new InvalidOperationException("windowMax>windowBase");
        if (Asserts.Enabled && !windowMatches.ScanIsEmpty())
            throw new InvalidOperationException("windowMatches.ScanIsEmpty()");
        if (Asserts.Enabled && !clauseWindowMatches.ScanIsEmpty())
            throw new InvalidOperationException("clauseWindowMatches.ScanIsEmpty()");
        if (iterators.IsEmpty())
        {
            // This happens if all clauses fully matched the window and there are deleted docs.
            windowMatches.Set(0, windowMax - windowBase);
        }
        else
        {
            DisiWrapper lead = iterators[0];
            if (lead.DocID < windowBase)
            {
                lead.Approximation.Advance(windowBase);
            }

            lead.IntoBitSet(windowMax, windowMatches, windowBase);
        }

        if (acceptDocs != null)
        {
            // Apply live docs.
            acceptDocs.ApplyMask(windowMatches, windowBase);
        }

        int windowSize = windowMax - windowBase;
        int threshold = windowSize / DensityThresholdInverse;
        // the leading clause at index 0 is already applied
        int upTo = 1;
        // Only compute the cardinality of the window if there are clauses left to apply.
        while (upTo < iterators.Count && windowMatches.Cardinality() >= threshold)
        {
            DisiWrapper other = iterators[upTo];
            if (other.DocID < windowBase)
            {
                other.Approximation.Advance(windowBase);
            }

            TwoPhaseIterator twoPhase = other.TwoPhase;
            if (twoPhase != null)
            {
                // Confirm only against docs that are still candidates: the default implementation walks
                // survivors one at a time, never decoding a doc another clause already excluded, while
                // implementations with real bulk support (e.g. a block-based skip index) can classify
                // whole spans of the candidate set without calling matches() at all.
                twoPhase.ApplyMask(windowMax, windowMatches, windowBase);
            }
            else
            {
                // Plain iterator: load its own matches in bulk and intersect.
                other.IntoBitSet(windowMax, clauseWindowMatches, windowBase);
                windowMatches.And(clauseWindowMatches);
                clauseWindowMatches.Clear();
            }

            upTo++;
        }

        if (upTo < iterators.Count)
        {
            // If the leading clause is sparse on this doc ID range or if the intersection became sparse
            // after applying a few clauses, we finish evaluating the intersection using the traditional
            // leap-frog approach. This proved important with a query such as "+secretary +of +state" on
            // wikibigall, where the intersection becomes sparse after intersecting "secretary" and
            // "state". As the leap-frog only visits surviving docs, two-phase clauses confirm matches()
            // here only on docs that no cheaper clause already excluded.
            for (int windowMatch = windowMatches.NextSetBit(0); windowMatch != DocIdSetIterator.NoMoreDocs;)
            {
                int doc = windowBase + windowMatch;
                // First confirm every remaining approximation is on doc...
                for (int i = upTo; i < iterators.Count; ++i)
                {
                    DocIdSetIterator other = iterators[i].Approximation;
                    int otherDoc = other.DocID;
                    if (otherDoc < doc)
                    {
                        otherDoc = other.Advance(doc);
                    }

                    if (doc != otherDoc)
                    {
                        windowMatch = Advance(windowMatches, otherDoc - windowBase);
                        goto continueAdvanceHead;
                    }
                }

                // ...then run the (more expensive) two-phase confirmations, only on surviving docs.
                for (int i = upTo; i < iterators.Count; ++i)
                {
                    TwoPhaseIterator twoPhase = iterators[i].TwoPhase;
                    if (twoPhase != null && twoPhase.Matches() == false)
                    {
                        windowMatch = Advance(windowMatches, windowMatch + 1);
                        goto continueAdvanceHead;
                    }
                }

                collector.Collect(doc);
                if (HasEnded)
                {
                    break;
                }

                windowMatch = Advance(windowMatches, windowMatch + 1);
            continueAdvanceHead:;
            }
        }
        else
        {
            collector.Collect(new BitSetDocIdStream(windowMatches, windowBase));
        }

        windowMatches.Clear();
    }

    // Confirm two-phase matches() only on docs that survived every approximation, without
    // materializing a window bit set. Cheaper than the bit-set path for sparse windows with a
    // skippable two-phase clause (see scoreWindow).
    private void ScoreWindowUsingLeapFrog(ILeafCollector collector, IBits acceptDocs, List<DocIdSetIterator> approximations, List<TwoPhaseIterator> twoPhases, int min, int max)
    {
        if (Asserts.Enabled && !(twoPhases.Count > 0))
            throw new InvalidOperationException("twoPhases.Count>0");
        if (Asserts.Enabled && !(approximations.Count >= twoPhases.Count))
            throw new InvalidOperationException("approximations.Count>=twoPhases.Count");
        if (approximations.Count == 1)
        {
            // scoreWindowUsingLeapFrog is only used if there is at least one two-phase iterator, so our
            // single clause is a two-phase iterator
            if (Asserts.Enabled && !(twoPhases.Count == 1))
                throw new InvalidOperationException("twoPhases.Count==1");
            DocIdSetIterator approximation = approximations[0];
            TwoPhaseIterator twoPhase = twoPhases[0];
            if (approximation.DocID < min)
            {
                approximation.Advance(min);
            }

            for (int doc = approximation.DocID; doc < max; doc = approximation.NextDoc())
            {
                if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                {
                    collector.Collect(doc);
                    if (HasEnded)
                    {
                        return;
                    }
                }
            }
        }
        else
        {
            DocIdSetIterator lead1 = approximations[0];
            DocIdSetIterator lead2 = approximations[1];
            if (lead1.DocID < min)
            {
                lead1.Advance(min);
            }

            for (int doc = lead1.DocID; doc < max;)
            {
                if (acceptDocs != null && acceptDocs[doc] == false)
                {
                    doc = lead1.NextDoc();
                    continue;
                }

                int doc2 = lead2.DocID;
                if (doc2 < doc)
                {
                    doc2 = lead2.Advance(doc);
                }

                if (doc != doc2)
                {
                    doc = lead1.Advance(Math.Min(doc2, max));
                    continue;
                }

                for (int i = 2; i < approximations.Count; ++i)
                {
                    DocIdSetIterator other = approximations[i];
                    int docN = other.DocID;
                    if (docN < doc)
                    {
                        docN = other.Advance(doc);
                    }

                    if (doc != docN)
                    {
                        doc = lead1.Advance(Math.Min(docN, max));
                        goto continueAdvanceHead;
                    }
                }

                foreach (TwoPhaseIterator twoPhase in twoPhases)
                {
                    if (twoPhase.Matches() == false)
                    {
                        doc = lead1.NextDoc();
                        goto continueAdvanceHead;
                    }
                }

                collector.Collect(doc);
                if (HasEnded)
                {
                    return;
                }

                doc = lead1.NextDoc();
            continueAdvanceHead:;
            }
        }
    }

    private bool HasEnded => ending != null && ending.HasEnded;

    public override long Cost => iterators[0].Approximation.Cost;
}
