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
internal sealed class DenseConjunctionBulkScorer : BulkScorer
{
    private record DisiWrapper(DocIdSetIterator approximation, TwoPhaseIterator twoPhase)
    {
        internal DisiWrapper(DocIdSetIterator iterator) : this(iterator, null)
        {
        }

        internal DisiWrapper(TwoPhaseIterator twoPhase) : this(twoPhase.approximation, twoPhase)
        {
        }

        internal virtual int DocID()
        {
            return approximation.DocID();
        }

        internal virtual int DocIDRunEnd()
        {
            if (twoPhase == null)
            {
                return approximation.DocIDRunEnd();
            }
            else
            {
                return twoPhase.DocIDRunEnd();
            }
        }

        internal virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (twoPhase == null)
            {
                approximation.IntoBitSet(upTo, bitSet, offset);
            }
            else
            {
                twoPhase.IntoBitSet(upTo, bitSet, offset);
            }
        }
    }

    // Use a small-ish window size to make sure that we can take advantage of gaps in the postings of
    // clauses that are not leading iteration.
    internal static readonly int WINDOW_SIZE = 4096;
    // Only use bit sets to compute the intersection if more than 1/32th of the docs are expected to
    // match. Experiments suggested that values that are a bit higher than this would work better, but
    // we're erring on the conservative side.
    internal static readonly int DENSITY_THRESHOLD_INVERSE = (sizeof(long) * 8) / 2;
    private readonly int maxDoc;
    private readonly IList<DisiWrapper> iterators;
    private readonly SimpleScorable scorable;
    private readonly FixedBitSet windowMatches = new FixedBitSet(WINDOW_SIZE);
    private readonly FixedBitSet clauseWindowMatches = new FixedBitSet(WINDOW_SIZE);
    private readonly IList<DisiWrapper> windowClauses = new List<DisiWrapper>();
    // Reused by the leap-frog path.
    private readonly IList<DocIdSetIterator> windowApproximations = new List<DocIdSetIterator>();
    private readonly IList<TwoPhaseIterator> windowTwoPhases = new List<TwoPhaseIterator>();
    internal static DenseConjunctionBulkScorer Of(IList<Scorer> filters, int maxDoc, float constantScore)
    {
        IList<DocIdSetIterator> iterators = new List<DocIdSetIterator>();
        IList<TwoPhaseIterator> twoPhases = new List<TwoPhaseIterator>();
        foreach (Scorer filter in filters)
        {
            TwoPhaseIterator twoPhase = filter.TwoPhaseIterator();
            if (twoPhase != null)
            {
                twoPhases.Add(twoPhase);
            }
            else
            {
                iterators.Add(filter.GetEnumerator());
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
        this.iterators.Sort(Comparator.ComparingInt<DisiWrapper>(((w) => w.twoPhase == null ? 0 : 1)).ThenComparingLong<DisiWrapper>(((w) => w.approximation.Cost())));
        this.scorable = new SimpleScorable();
        scorable.score = constantScore;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        collector.SetScorer(scorable);
        IList<DisiWrapper> iterators = this.iterators;
        if (collector.CompetitiveIterator() != null)
        {
            iterators = new List<DisiWrapper>(iterators);
            iterators.Add(new DisiWrapper(collector.CompetitiveIterator()));
        }

        foreach (DisiWrapper w in iterators)
        {
            min = Math.Max(min, w.approximation.DocID());
        }

        max = Math.Min(max, maxDoc);
        DisiWrapper lead = iterators[0];
        if (lead.DocID() < min)
        {
            min = lead.approximation.Advance(min);
        }

        while (min < max)
        {
            if (scorable.minCompetitiveScore > scorable.score)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            min = ScoreWindow(collector, acceptDocs, iterators, min, max);
        }

        if (lead.DocID() > max)
        {
            return lead.DocID();
        }
        else if (max >= maxDoc)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }
        else
        {
            return max;
        }
    }

    private static int Advance(FixedBitSet set, int i)
    {
        if (i >= WINDOW_SIZE)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }
        else
        {
            return set.NextSetBit(i);
        }
    }

    private int ScoreWindow(LeafCollector collector, Bits acceptDocs, IList<DisiWrapper> iterators, int min, int max)
    {
        // Advance all iterators to the first doc that is greater than or equal to min. This is
        // important as this is the only place where we can take advantage of a large gap between
        // consecutive matches in any clause.
        foreach (DisiWrapper w in iterators)
        {
            if (w.DocID() >= min)
            {
                min = w.DocID();
            }
            else
            {
                min = w.approximation.Advance(min);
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
        // small thanks to the WINDOW_SIZE/2 threshold.
        int minDocIDRunEnd = max;
        int minRunEndThreshold = MathUtil.UnsignedMin(min + WINDOW_SIZE / 2, max);
        foreach (DisiWrapper w in iterators)
        {
            int docIdRunEnd = w.DocIDRunEnd();
            if (w.DocID() > min || docIdRunEnd < minRunEndThreshold)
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

        int bitsetWindowMax = MathUtil.UnsignedMin(minDocIDRunEnd, WINDOW_SIZE + min);
        // The bit-set path pays a fixed per-window cost (materialize the lead, applyMask, cardinality,
        // BitSetDocIdStream); it wins when most candidates must be tested anyway. But for a sparse
        // window confirmed by a two-phase clause that can be skipped, plain leap-frog -- which only
        // touches surviving docs and never materializes a bit set -- is cheaper.
        //
        // A two-phase clause whose approximation matches every doc (cost >= maxDoc, e.g. a skip-indexed
        // doc-values range, whose block iterator reports NO_MORE_DOCS) cannot be skipped and stays on
        // the bit-set path for its vectorized intoBitSet. A selective approximation (cost < maxDoc,
        // e.g. a phrase) can be skipped, so a sparse window is cheaper via leap-frog.
        bool skippableTwoPhase = false;
        foreach (DisiWrapper w in windowClauses)
        {
            if (w.twoPhase != null && w.approximation.Cost() < maxDoc)
            {
                skippableTwoPhase = true;
                break;
            }
        }

        // "sparse" mirrors the bit set's own WINDOW_SIZE/4 bulk-confirm cutoff (leadCost <= maxDoc/4).
        bool sparse = windowClauses.IsEmpty() == false && windowClauses[0].approximation.Cost() <= (long)(maxDoc) / 4;
        if (skippableTwoPhase && sparse)
        {
            foreach (DisiWrapper w in windowClauses)
            {
                windowApproximations.Add(w.approximation);
                if (w.twoPhase != null)
                {
                    windowTwoPhases.Add(w.twoPhase);
                }
            }

            windowTwoPhases.Sort(Comparator.ComparingDouble<TwoPhaseIterator>(v=>v.MatchCost()));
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

    private void ScoreWindowUsingBitSet(LeafCollector collector, Bits acceptDocs, IList<DisiWrapper> iterators, int windowBase, int windowMax)
    {
        if (!(windowMax > windowBase))
            throw new InvalidOperationException("windowMax>windowBase");
        if (!(windowMatches.ScanIsEmpty()))
            throw new InvalidOperationException("windowMatches.ScanIsEmpty()");
        if (!(clauseWindowMatches.ScanIsEmpty()))
            throw new InvalidOperationException("clauseWindowMatches.ScanIsEmpty()");
        if (iterators.IsEmpty())
        {
            // This happens if all clauses fully matched the window and there are deleted docs.
            windowMatches.Set(0, windowMax - windowBase);
        }
        else
        {
            DisiWrapper lead = iterators[0];
            if (lead.DocID() < windowBase)
            {
                lead.approximation.Advance(windowBase);
            }

            lead.IntoBitSet(windowMax, windowMatches, windowBase);
        }

        if (acceptDocs != null)
        {
            // Apply live docs.
            acceptDocs.ApplyMask(windowMatches, windowBase);
        }

        int windowSize = windowMax - windowBase;
        int threshold = windowSize / DENSITY_THRESHOLD_INVERSE;
        // Above this many surviving docs, decoding a two-phase clause's whole window in one shot beats
        // confirming each survivor one at a time; below it we confirm survivors only.
        int bulkConfirmThreshold = windowSize / 4;
        // the leading clause at index 0 is already applied
        int upTo = 1;
        for (int cardinality = windowMatches.Cardinality(); upTo < iterators.Count && cardinality >= threshold; upTo++, cardinality = windowMatches.Cardinality())
        {
            DisiWrapper other = iterators[upTo];
            if (other.DocID() < windowBase)
            {
                other.approximation.Advance(windowBase);
            }

            TwoPhaseIterator twoPhase = other.twoPhase;
            if (twoPhase != null && cardinality < bulkConfirmThreshold)
            {
                // Sparse survivors + per-doc confirmation: confirm only the docs that survived the cheaper
                // clauses (the bit set gates matches()), never decoding a doc another clause excluded.
                DocIdSetIterator approximation = other.approximation;
                for (int windowMatch = windowMatches.NextSetBit(0); windowMatch != DocIdSetIterator.NO_MORE_DOCS;)
                {
                    int doc = windowBase + windowMatch;
                    int otherDoc = approximation.DocID();
                    if (otherDoc < doc)
                    {
                        otherDoc = approximation.Advance(doc);
                    }

                    if (otherDoc != doc || twoPhase.Matches() == false)
                    {
                        windowMatches.Clear(windowMatch);
                    }

                    windowMatch = Advance(windowMatches, windowMatch + 1);
                }
            }
            else
            {
                // Dense survivors, or a plain iterator: load this clause's matches in bulk and intersect.
                // For a two-phase clause this still confirms matches() via its (possibly vectorized)
                // intoBitSet.
                other.IntoBitSet(windowMax, clauseWindowMatches, windowBase);
                windowMatches.And(clauseWindowMatches);
                clauseWindowMatches.Clear();
            }
        }

        if (upTo < iterators.Count)
        {
            // If the leading clause is sparse on this doc ID range or if the intersection became sparse
            // after applying a few clauses, we finish evaluating the intersection using the traditional
            // leap-frog approach. This proved important with a query such as "+secretary +of +state" on
            // wikibigall, where the intersection becomes sparse after intersecting "secretary" and
            // "state". As the leap-frog only visits surviving docs, two-phase clauses confirm matches()
            // here only on docs that no cheaper clause already excluded.
            advanceHead:
                for (int windowMatch = windowMatches.NextSetBit(0); windowMatch != DocIdSetIterator.NO_MORE_DOCS;)
                {
                    int doc = windowBase + windowMatch;
                    // First confirm every remaining approximation is on doc...
                    for (int i = upTo; i < iterators.Count; ++i)
                    {
                        DocIdSetIterator other = iterators[i].approximation;
                        int otherDoc = other.DocID();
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
                        TwoPhaseIterator twoPhase = iterators[i].twoPhase;
                        if (twoPhase != null && twoPhase.Matches() == false)
                        {
                            windowMatch = Advance(windowMatches, windowMatch + 1);
                            goto continueAdvanceHead;
                        }
                    }

                    collector.Collect(doc);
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
    private static void ScoreWindowUsingLeapFrog(LeafCollector collector, Bits acceptDocs, IList<DocIdSetIterator> approximations, IList<TwoPhaseIterator> twoPhases, int min, int max)
    {
        if (!(twoPhases.Count > 0))
            throw new InvalidOperationException("twoPhases.Count>0");
        if (!(approximations.Count >= twoPhases.Count))
            throw new InvalidOperationException("approximations.Count>=twoPhases.Count");
        if (approximations.Count == 1)
        {
            // scoreWindowUsingLeapFrog is only used if there is at least one two-phase iterator, so our
            // single clause is a two-phase iterator
            if (!(twoPhases.Count == 1))
                throw new InvalidOperationException("twoPhases.Count==1");
            DocIdSetIterator approximation = approximations[0];
            TwoPhaseIterator twoPhase = twoPhases[0];
            if (approximation.DocID() < min)
            {
                approximation.Advance(min);
            }

            for (int doc = approximation.DocID(); doc < max; doc = approximation.NextDoc())
            {
                if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                {
                    collector.Collect(doc);
                }
            }
        }
        else
        {
            DocIdSetIterator lead1 = approximations[0];
            DocIdSetIterator lead2 = approximations[1];
            if (lead1.DocID() < min)
            {
                lead1.Advance(min);
            }

            advanceHead:
                for (int doc = lead1.DocID(); doc < max;)
                {
                    if (acceptDocs != null && acceptDocs[doc] == false)
                    {
                        doc = lead1.NextDoc();
                        continue;
                    }

                    int doc2 = lead2.DocID();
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
                        int docN = other.DocID();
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
                    doc = lead1.NextDoc();
                    continueAdvanceHead:;
                }
        }
    }

    public override long Cost()
    {
        return iterators[0].approximation.Cost();
    }
}