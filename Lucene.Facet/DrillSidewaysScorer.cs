using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

internal class DrillSidewaysScorer : BulkScorer
{
    private static readonly IComparer<DocsAndCost> ApproximationComparator = Comparer<DocsAndCost>.Create((a, b) => a.cost.CompareTo(b.cost));

    private static readonly IComparer<DocsAndCost> TwoPhaseComparator = Comparer<DocsAndCost>.Create((a, b) => FloatUtils.Compare(a.matchCost, b.matchCost));

    // private static boolean DEBUG = false;
    private readonly DocsAndCost[] dims;

    // DrillDown DocsEnums:
    private readonly Scorer baseScorer;
    private readonly DocIdSetIterator baseIterator;
    private readonly DocIdSetIterator baseApproximation;
    private readonly TwoPhaseIterator baseTwoPhase;

    private readonly LeafReaderContext context;

    /// <summary>
    /// How hits and near-misses are found.
    /// </summary>
    internal enum Strategy
    {
        /// <summary>
        /// Iterates over the base query and checks the dims on each of its docs.
        /// </summary>
        QueryFirst, /** Fills windows of doc IDs with the first two dims, then checks the base query and others. */ DrillDownAdvance, /** Fills windows of doc IDs with the base query, then checks all dims. */ Union
    }

    // pkg-private for testing
    internal readonly Strategy strategy;

    private static readonly int Chunk = 2048;
    private static readonly int Mask = Chunk - 1;

    // null if the strategy is QUERY_FIRST
    private readonly Window window;

    private int collectDocID = -1;
    private float collectScore;

    internal DrillSidewaysScorer(LeafReaderContext context, Scorer baseScorer, DocsAndCost[] dims, bool scoreSubDocsAtOnce)
    {
        this.dims = dims;
        this.context = context;
        this.baseScorer = baseScorer;
        this.baseIterator = baseScorer.GetIterator();
        this.baseTwoPhase = baseScorer.GetTwoPhaseIterator();
        if (baseTwoPhase != null)
        {
            this.baseApproximation = baseTwoPhase.Approximation;
        }
        else
        {
            this.baseApproximation = baseIterator;
        }

        // some scorers, eg ReqExlScorer, can hit NPE if cost is called after nextDoc
        long baseQueryCost = baseIterator.Cost;
        int numDims = dims.Length;

        long drillDownCost = 0;
        for (int dim = 0; dim < numDims; dim++)
        {
            drillDownCost += dims[dim].approximation.Cost;
        }

        long drillDownAdvancedCost = 0;
        if (numDims > 1)
        {
            drillDownAdvancedCost = dims[1].approximation.Cost;
        }

        if (scoreSubDocsAtOnce || baseQueryCost < drillDownCost / 10)
        {
            strategy = Strategy.QueryFirst;
        }
        else if (numDims > 1 && drillDownAdvancedCost < baseQueryCost / 10)
        {
            strategy = Strategy.DrillDownAdvance;
        }
        else
        {
            strategy = Strategy.Union;
        }

        window = strategy == Strategy.QueryFirst ? null : new Window();
    }

    public override long Cost => baseIterator.Cost;

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        int maxDoc = context.Reader.MaxDoc;
        max = Math.Min(max, maxDoc);
        int next = max;
        if (min < max)
        {
            // The iterators may already be past min after scoring the previous range:
            foreach (DocsAndCost dim in dims)
            {
                AdvanceIfBehind(min, dim.approximation);
            }

            // TODO: What's the right behavior when a collector throws CollectionTerminatedException?
            // Should we stop scoring immediately (what we're doing now), or should we keep scoring until
            // all collectors throw? Should users be able to specify somehow?

            // Hits and near-misses match the base query, so the next one is on or after the base
            // iterator when scoring stops:
            switch (strategy)
            {
                case Strategy.QueryFirst:
                    {
                        AdvanceIfBehind(min, baseApproximation);
                        DoQueryFirstScoring(acceptDocs, collector, dims, max);
                        next = baseApproximation.DocID;
                    }

                    break;
                case Strategy.DrillDownAdvance:
                    {
                        AdvanceIfBehind(min, baseIterator);
                        DoDrillDownAdvanceScoring(acceptDocs, collector, dims, min, max);
                        // The base iterator is advanced lazily, but hits and near-misses also match the
                        // first or the second dim, whose iterators are on or after max:
                        int nextDimsDoc = Math.Min(dims[0].approximation.DocID, dims[1].approximation.DocID);
                        next = Math.Max(baseIterator.DocID, nextDimsDoc);
                    }

                    break;
                case Strategy.Union:
                    {
                        AdvanceIfBehind(min, baseIterator);
                        DoUnionScoring(acceptDocs, collector, dims, min, max);
                        next = baseIterator.DocID;
                    }

                    break;
            }

            if (Asserts.Enabled && !(next >= max))
                throw new InvalidOperationException("next=" + next + " max=" + max);
        }

        return next >= maxDoc ? DocIdSetIterator.NoMoreDocs : next;
    }

    /// <summary>
    /// Query-first scoring specialization when there is only one drill-sideways dimension, which is
    /// likely a common scenario.
    /// </summary>
    private void DoQueryFirstScoringSingleDim(IBits acceptDocs, ILeafCollector collector, DocsAndCost dim, int max)
    {
        int docID = baseApproximation.DocID;
        while (docID < max)
        {
            if (Asserts.Enabled && !(docID == baseApproximation.DocID))
                throw new InvalidOperationException("docID==baseApproximation.DocID");

            if (acceptDocs != null && acceptDocs.Get(docID) == false)
            {
                docID = baseApproximation.NextDoc();
                continue;
            }

            if (baseTwoPhase != null && baseTwoPhase.Matches() == false)
            {
                docID = baseApproximation.NextDoc();
                continue;
            }

            // We have either a near-miss or full match. Check the sideways dim to see which it is:
            collectDocID = docID;
            if (AdvanceIfBehind(docID, dim.approximation) != docID || (dim.twoPhase != null && dim.twoPhase.Matches() == false))
            {
                // The sideways dim missed, so we have a "near miss":
                CollectNearMiss(dim.sidewaysLeafCollector);
            }
            else
            {
                // Hit passed all filters, so it's "real":
                CollectHit(collector, dim);
            }

            docID = baseApproximation.NextDoc();
        }
    }

    /// <summary>
    /// Used when base query is highly constraining vs the drilldowns, or when the docs must be scored
    /// at once (i.e., like BooleanScorer2, not BooleanScorer).
    /// </summary>
    private void DoQueryFirstScoring(IBits acceptDocs, ILeafCollector collector, DocsAndCost[] dims, int max)
    {
        collector = ScoreCachingWrappingScorer.Wrap(collector);
        SetScorer(collector, baseScorer);

        // Specialize the single-dim use-case as we have a more efficient implementation for that:
        if (dims.Length == 1)
        {
            DoQueryFirstScoringSingleDim(acceptDocs, collector, dims[0], max);
            return;
        }

        // Sort our sideways dims by approximation cost so we can advance the lower cost ones first:
        IList<DocsAndCost> sidewaysDims = new List<DocsAndCost>(dims.Length);
        sidewaysDims.AddAll(ListUtils.Of(dims));
        CollectionUtil.TimSort(sidewaysDims, ApproximationComparator);

        // Maintain (optional) subset of sideways dims that support two-phase iteration, sorted by
        // matchCost:
        IList<DocsAndCost> sidewaysTwoPhaseDims = null;
        foreach (DocsAndCost dim in dims)
        {
            if (dim.twoPhase != null)
            {
                if (sidewaysTwoPhaseDims == null)
                {
                    sidewaysTwoPhaseDims = new List<DocsAndCost>();
                }

                sidewaysTwoPhaseDims.Add(dim);
            }
        }

        if (sidewaysTwoPhaseDims != null)
        {
            CollectionUtil.TimSort(sidewaysTwoPhaseDims, TwoPhaseComparator);
        }

        // We keep track of a "runaway" dimension, which is a previously "near missed" dimension that
        // has advanced beyond the docID the rest of the dimensions are positioned on. This functions
        // a bit like the "head" queue in WANDScorer's "min should match" implementation. We use a
        // single-valued PQ ordered by docID to easily determine the "closest" runaway dim we'll use
        // for advancing in the case that multiple dim approximations miss.
        PriorityQueue<DocsAndCost> runawayDim = PriorityQueue<DocsAndCost>.UsingComparator(1, Comparer<DocsAndCost>.Create((a, b) => a.approximation.DocID.CompareTo(b.approximation.DocID)));

        int docID = baseApproximation.DocID;

    nextDoc:
        while (docID < max)
        {
            if (Asserts.Enabled && !(docID == baseApproximation.DocID))
                throw new InvalidOperationException("docID==baseApproximation.DocID");

            if (acceptDocs != null && acceptDocs.Get(docID) == false)
            {
                docID = baseApproximation.NextDoc();
                continue;
            }

            // If we carried a "runaway" over from the last iteration, see if we've "caught up" yet:
            DocsAndCost runaway = runawayDim.Top;
            if (runaway != null && runaway.approximation.DocID <= docID)
            {
                runawayDim.Clear();
                runaway = null;
            }

            // Check the sideways dim approximations. At most, one dim is allowed to miss for the doc
            // to be a near-miss or full match. If multiple sideways dims miss, we move on:
            foreach (DocsAndCost dim in sidewaysDims)
            {
                int dimDocID = AdvanceIfBehind(docID, dim.approximation);
                if (dimDocID != docID && dim != runaway)
                {
                    DocsAndCost evicted = runawayDim.InsertWithOverflow(dim);
                    if (evicted != null)
                    {
                        // More than one dim has advanced beyond docID, so we jump ahead to the "closer" of
                        // the two:
                        int next = evicted.approximation.DocID;
                        docID = baseApproximation.Advance(next);
                        continue nextDoc;
                    }
                }
            }

            // At this point, we have an "approximate" near-miss or full match, but we still need
            // to confirm two-phase iterators. First, check the base two-phase (it's always required):
            if (baseTwoPhase != null && baseTwoPhase.Matches() == false)
            {
                docID = baseApproximation.NextDoc();
                continue;
            }

            // If we have two-phase iterators for our sideways dims, check them now. At most, one
            // sideways dim can miss for the doc to be a near-miss or full match. If more than one misses
            // we move on:
            DocsAndCost failedDim = runawayDim.Top;
            if (sidewaysTwoPhaseDims != null)
            {
                if (failedDim == null)
                {
                    // If all sideways dims matched in their approximation phase, then we can allow one
                    // second-phase check to fail:
                    foreach (DocsAndCost dim in sidewaysTwoPhaseDims)
                    {
                        if (Asserts.Enabled && !(dim.approximation.DocID == docID))
                            throw new InvalidOperationException("dim.approximation.DocID==docID");
                        if (dim.twoPhase.Matches() == false)
                        {
                            if (failedDim != null)
                            {
                                // Two second-phase checks have failed, so we move on:
                                docID = baseApproximation.NextDoc();
                                continue nextDoc;
                            }
                            else
                            {
                                failedDim = dim;
                            }
                        }
                    }
                }
                else
                {
                    // If a sideways dim failed the approximate check, then no second-phase checks can fail:
                    foreach (DocsAndCost dim in sidewaysTwoPhaseDims)
                    {
                        if (failedDim == dim)
                        {
                            continue;
                        }

                        if (Asserts.Enabled && !(dim.approximation.DocID == docID))
                            throw new InvalidOperationException("dim.approximation.DocID==docID");
                        if (dim.twoPhase.Matches() == false)
                        {
                            docID = baseApproximation.NextDoc();
                            continue nextDoc;
                        }
                    }
                }
            }

            collectDocID = docID;
            if (failedDim == null)
            {
                // Hit passed all filters, so it's "real":
                CollectHit(collector, sidewaysDims);
            }
            else
            {
                // Hit missed exactly one dim:
                CollectNearMiss(failedDim.sidewaysLeafCollector);
            }

            docID = baseApproximation.NextDoc();
        }
    }

    private static int AdvanceIfBehind(int docID, DocIdSetIterator iterator)
    {
        if (iterator.DocID < docID)
        {
            return iterator.Advance(docID);
        }
        else
        {
            return iterator.DocID;
        }
    }

    /// <summary>
    /// Used when drill downs are highly constraining vs baseQuery.
    /// </summary>
    private void DoDrillDownAdvanceScoring(IBits acceptDocs, ILeafCollector collector, DocsAndCost[] dims, int min, int max)
    {
        SetScorer(collector, new ScoreScorable(this));
        int numDims = dims.Length;
        int[] filledSlots = window.filledSlots;
        int[] docIDs = window.docIDs;
        float[] scores = window.scores;
        int[] missingDims = window.missingDims;
        int[] counts = window.counts;
        FixedBitSet seen = window.seen;

        // if (DEBUG) {
        //  System.out.println("  doDrillDownAdvanceScoring");
        // }

        // Windows are aligned on CHUNK so that slots are in the order of doc IDs:
        int nextChunkStart = Math.Min((min & ~Mask) + Chunk, max);

        while (true)
        {
            // if (DEBUG) {
            //  System.out.println("\ncycle nextChunkStart=" + nextChunkStart + " docIds[0]=" +
            // docIDs[0]);
            // }

            // First dim:
            // if (DEBUG) {
            //  System.out.println("  dim0");
            // }
            DocsAndCost dc = dims[0];
            int docID = dc.approximation.DocID;
            while (docID < nextChunkStart)
            {
                if (acceptDocs == null || acceptDocs.Get(docID))
                {
                    int slot = docID & Mask;

                    if (docIDs[slot] != docID && (dc.twoPhase == null || dc.twoPhase.Matches()))
                    {
                        seen.Set(slot);
                        // Mark slot as valid:
                        // if (DEBUG) {
                        //  System.out.println("    set docID=" + docID + " id=" +
                        // context.reader().document(docID).get("id"));
                        // }
                        docIDs[slot] = docID;
                        missingDims[slot] = 1;
                        counts[slot] = 1;
                    }
                }

                docID = dc.approximation.NextDoc();
            }

            // Second dim:
            // if (DEBUG) {
            //  System.out.println("  dim1");
            // }
            dc = dims[1];
            docID = dc.approximation.DocID;
            while (docID < nextChunkStart)
            {
                if ((acceptDocs == null || acceptDocs.Get(docID)) && (dc.twoPhase == null || dc.twoPhase.Matches()))
                {
                    int slot = docID & Mask;

                    if (docIDs[slot] != docID)
                    {
                        // Mark slot as valid:
                        seen.Set(slot);
                        // if (DEBUG) {
                        //  System.out.println("    set docID=" + docID + " missingDim=0 id=" +
                        // context.reader().document(docID).get("id"));
                        // }
                        docIDs[slot] = docID;
                        missingDims[slot] = 0;
                        counts[slot] = 1;
                    }
                    else
                    {
                        // TODO: single-valued dims will always be true
                        // below; we could somehow specialize
                        if (missingDims[slot] >= 1)
                        {
                            missingDims[slot] = 2;
                            counts[slot] = 2;
                            // if (DEBUG) {
                            //  System.out.println("    set docID=" + docID + " missingDim=2 id=" +
                            // context.reader().document(docID).get("id"));
                            // }
                        }
                        else
                        {
                            counts[slot] = 1;
                            // if (DEBUG) {
                            //  System.out.println("    set docID=" + docID + " missingDim=" + missingDims[slot] +
                            // " id=" + context.reader().document(docID).get("id"));
                            // }
                        }
                    }
                }

                docID = dc.approximation.NextDoc();
            }

            // After this we can "upgrade" to conjunction, because
            // any doc not seen by either dim 0 or dim 1 cannot be
            // a hit or a near miss:

            // if (DEBUG) {
            //  System.out.println("  baseScorer");
            // }

            // Fold in baseScorer, using advance:
            int filledCount = 0;
            int slot0 = 0;
            while (slot0 < Chunk && (slot0 = seen.NextSetBit(slot0)) != DocIdSetIterator.NoMoreDocs)
            {
                int ddDocID = docIDs[slot0];
                if (Asserts.Enabled && !(ddDocID != -1))
                    throw new InvalidOperationException("ddDocID!=-1");

                int baseDocID = baseIterator.DocID;
                if (baseDocID < ddDocID)
                {
                    baseDocID = baseIterator.Advance(ddDocID);
                }

                if (baseDocID == ddDocID)
                {
                    // if (DEBUG) {
                    //  System.out.println("    keep docID=" + ddDocID + " id=" +
                    // context.reader().document(ddDocID).get("id"));
                    // }
                    scores[slot0] = baseScorer.Score();
                    filledSlots[filledCount++] = slot0;
                    counts[slot0]++;
                }
                else
                {
                    // if (DEBUG) {
                    //  System.out.println("    no docID=" + ddDocID + " id=" +
                    // context.reader().document(ddDocID).get("id"));
                    // }
                    docIDs[slot0] = -1;

                    // TODO: we could jump slot0 forward to the
                    // baseDocID ... but we'd need to set docIDs for
                    // intervening slots to -1
                }

                slot0++;
            }

            seen.Clear(0, Chunk);

            if (filledCount == 0)
            {
                if (nextChunkStart >= max)
                {
                    break;
                }

                nextChunkStart = Math.Min(nextChunkStart + Chunk, max);
                continue;
            }

            // TODO: factor this out & share w/ union scorer,
            // except we start from dim=2 instead:
            for (int dim = 2; dim < numDims; dim++)
            {
                // if (DEBUG) {
                //  System.out.println("  dim=" + dim + " [" + dims[dim].dim + "]");
                // }
                dc = dims[dim];
                docID = dc.approximation.DocID;
                while (docID < nextChunkStart)
                {
                    int slot = docID & Mask;
                    if (docIDs[slot] == docID && counts[slot] >= dim && (dc.twoPhase == null || dc.twoPhase.Matches()))
                    {
                        // TODO: single-valued dims will always be true
                        // below; we could somehow specialize
                        if (missingDims[slot] >= dim)
                        {
                            // if (DEBUG) {
                            //  System.out.println("    set docID=" + docID + " count=" + (dim+2));
                            // }
                            missingDims[slot] = dim + 1;
                            counts[slot] = dim + 2;
                        }
                        else
                        {
                            // if (DEBUG) {
                            //  System.out.println("    set docID=" + docID + " missing count=" + (dim+1));
                            // }
                            counts[slot] = dim + 1;
                        }
                    }

                    // TODO: sometimes use advance?
                    docID = dc.approximation.NextDoc();
                }
            }

            // Collect:
            // if (DEBUG) {
            //  System.out.println("  now collect: " + filledCount + " hits");
            // }
            for (int i = 0; i < filledCount; i++)
            {
                int slot = filledSlots[i];
                collectDocID = docIDs[slot];
                collectScore = scores[slot];
                // if (DEBUG) {
                //  System.out.println("    docID=" + docIDs[slot] + " count=" + counts[slot]);
                // }
                if (counts[slot] == 1 + numDims)
                {
                    CollectHit(collector, dims);
                }
                else if (counts[slot] == numDims)
                {
                    CollectNearMiss(dims[missingDims[slot]].sidewaysLeafCollector);
                }
            }

            if (nextChunkStart >= max)
            {
                break;
            }

            nextChunkStart = Math.Min(nextChunkStart + Chunk, max);
        }
    }

    private void DoUnionScoring(IBits acceptDocs, ILeafCollector collector, DocsAndCost[] dims, int min, int max)
    {
        // if (DEBUG) {
        //  System.out.println("  doUnionScoring");
        // }
        SetScorer(collector, new ScoreScorable(this));
        int numDims = dims.Length;
        int[] filledSlots = window.filledSlots;
        int[] docIDs = window.docIDs;
        float[] scores = window.scores;
        int[] missingDims = window.missingDims;
        int[] counts = window.counts;

        // NOTE: this is basically a specialized version of
        // BooleanScorer, to the minShouldMatch=N-1 case, but
        // carefully tracking which dimension failed to match

        // Windows are aligned on CHUNK like in doDrillDownAdvanceScoring:
        int nextChunkStart = Math.Min((min & ~Mask) + Chunk, max);

        while (true)
        {
            // if (DEBUG) {
            //  System.out.println("\ncycle nextChunkStart=" + nextChunkStart + " docIds[0]=" +
            // docIDs[0]);
            // }
            int filledCount = 0;
            int docID = baseIterator.DocID;

            // if (DEBUG) {
            //  System.out.println("  base docID=" + docID);
            // }
            while (docID < nextChunkStart)
            {
                if (acceptDocs == null || acceptDocs.Get(docID))
                {
                    int slot = docID & Mask;
                    // if (DEBUG) {
                    //  System.out.println("    docIDs[slot=" + slot + "]=" + docID + " id=" +
                    // context.reader().document(docID).get("id"));
                    // }

                    // Mark slot as valid:
                    if (Asserts.Enabled && !(docIDs[slot] != docID))
                        throw new InvalidOperationException("slot=" + slot + " docID=" + docID);
                    docIDs[slot] = docID;
                    scores[slot] = baseScorer.Score();
                    filledSlots[filledCount++] = slot;
                    missingDims[slot] = 0;
                    counts[slot] = 1;
                }

                docID = baseIterator.NextDoc();
            }

            if (filledCount == 0)
            {
                if (nextChunkStart >= max)
                {
                    break;
                }

                nextChunkStart = Math.Min(nextChunkStart + Chunk, max);
                continue;
            }

            // First drill-down dim, basically adds SHOULD onto
            // the baseQuery:
            // if (DEBUG) {
            //  System.out.println("  dim=0 [" + dims[0].dim + "]");
            // }
            {
                DocsAndCost dc = dims[0];
                docID = dc.approximation.DocID;
                // if (DEBUG) {
                //  System.out.println("    start docID=" + docID);
                // }
                while (docID < nextChunkStart)
                {
                    int slot = docID & Mask;
                    if (docIDs[slot] == docID /* this also checks that the doc is not deleted */ && (dc.twoPhase == null || dc.twoPhase.Matches()))
                    {
                        // if (DEBUG) {
                        //  System.out.println("      set docID=" + docID + " count=2");
                        // }
                        missingDims[slot] = 1;
                        counts[slot] = 2;
                    }

                    docID = dc.approximation.NextDoc();
                }
            }

            for (int dim = 1; dim < numDims; dim++)
            {
                // if (DEBUG) {
                //  System.out.println("  dim=" + dim + " [" + dims[dim].dim + "]");
                // }
                DocsAndCost dc = dims[dim];
                docID = dc.approximation.DocID;
                // if (DEBUG) {
                //  System.out.println("    start docID=" + docID);
                // }
                while (docID < nextChunkStart)
                {
                    int slot = docID & Mask;
                    if (docIDs[slot] == docID /* also means that the doc is not deleted */ && counts[slot] >= dim && (dc.twoPhase == null || dc.twoPhase.Matches()))
                    {
                        // This doc is still in the running...
                        // TODO: single-valued dims will always be true
                        // below; we could somehow specialize
                        if (missingDims[slot] >= dim)
                        {
                            // if (DEBUG) {
                            //  System.out.println("      set docID=" + docID + " count=" + (dim+2));
                            // }
                            missingDims[slot] = dim + 1;
                            counts[slot] = dim + 2;
                        }
                        else
                        {
                            // if (DEBUG) {
                            //  System.out.println("      set docID=" + docID + " missing count=" + (dim+1));
                            // }
                            counts[slot] = dim + 1;
                        }
                    }

                    docID = dc.approximation.NextDoc();
                }
            }

            // Collect:
            // System.out.println("  now collect: " + filledCount + " hits");
            for (int i = 0; i < filledCount; i++)
            {
                // NOTE: This is actually in-order collection,
                // because we only accept docs originally returned by
                // the baseScorer (ie that Scorer is AND'd)
                int slot = filledSlots[i];
                collectDocID = docIDs[slot];
                collectScore = scores[slot];
                // if (DEBUG) {
                //  System.out.println("    docID=" + docIDs[slot] + " count=" + counts[slot]);
                // }
                // System.out.println("  collect doc=" + collectDocID + " main.freq=" + (counts[slot]-1) + "
                // main.doc=" + collectDocID + " exactCount=" + numDims);
                if (counts[slot] == 1 + numDims)
                {
                    // System.out.println("    hit");
                    CollectHit(collector, dims);
                }
                else if (counts[slot] == numDims)
                {
                    // System.out.println("    sw");
                    CollectNearMiss(dims[missingDims[slot]].sidewaysLeafCollector);
                }
            }

            if (nextChunkStart >= max)
            {
                break;
            }

            nextChunkStart = Math.Min(nextChunkStart + Chunk, max);
        }
    }

    private void CollectHit(ILeafCollector collector, DocsAndCost[] dims)
    {
        // if (DEBUG) {
        //  System.out.println("      hit");
        // }
        collector.Collect(collectDocID);

        // TODO: we could "fix" faceting of the sideways counts
        // to do this "union" (of the drill down hits) in the
        // end instead:

        // Tally sideways counts:
        foreach (DocsAndCost dim in dims)
        {
            dim.sidewaysLeafCollector.Collect(collectDocID);
        }
    }

    private void CollectHit(ILeafCollector collector, DocsAndCost dim)
    {
        collector.Collect(collectDocID);

        // Tally sideways count:
        dim.sidewaysLeafCollector.Collect(collectDocID);
    }

    private void CollectHit(ILeafCollector collector, IList<DocsAndCost> dims)
    {
        collector.Collect(collectDocID);

        // Tally sideways counts:
        foreach (DocsAndCost dim in dims)
        {
            dim.sidewaysLeafCollector.Collect(collectDocID);
        }
    }

    private void CollectNearMiss(ILeafCollector sidewaysCollector)
    {
        // if (DEBUG) {
        //  System.out.println("      missingDim=" + dim);
        // }
        sidewaysCollector.Collect(collectDocID);
    }

    private void SetScorer(ILeafCollector mainCollector, Scorable scorer)
    {
        mainCollector.SetScorer(scorer);
        foreach (DocsAndCost dim in dims)
        {
            dim.sidewaysLeafCollector.SetScorer(scorer);
        }
    }

    /// <summary>
    /// Per-window state of the DRILL_DOWN_ADVANCE and UNION strategies, reused across calls.
    /// </summary>
    private sealed class Window
    {
        internal readonly int[] filledSlots = new int[Chunk];
        internal readonly int[] docIDs = new int[Chunk];
        internal readonly float[] scores = new float[Chunk];
        internal readonly int[] missingDims = new int[Chunk];
        internal readonly int[] counts = new int[Chunk];
        // only used by DRILL_DOWN_ADVANCE
        internal readonly FixedBitSet seen = new FixedBitSet(Chunk);

        internal Window()
        {
            // slots are zero-initialized, so doc 0 must not match its slot before it is filled
            docIDs[0] = -1;
        }
    }

    private sealed class ScoreScorable(DrillSidewaysScorer pclass) : Scorable
    {
        public override float Score()
        {
            return pclass.collectScore;
        }

        public override ICollection<ChildScorable> GetChildren()
        {
            return Collections.SingletonList(new ChildScorable(pclass.baseScorer, "MUST"));
        }
    }

    internal class DocsAndCost
    {
        // approximation of matching docs, or the scorer itself
        internal readonly DocIdSetIterator approximation;
        internal readonly long cost;
        // two-phase confirmation, or null if the approximation is accurate
        internal readonly TwoPhaseIterator twoPhase;
        internal readonly float matchCost;
        internal readonly ILeafCollector sidewaysLeafCollector;

        internal DocsAndCost(Scorer scorer, ILeafCollector sidewaysLeafCollector)
        {
            TwoPhaseIterator twoPhase = scorer.GetTwoPhaseIterator();
            if (twoPhase == null)
            {
                this.approximation = scorer.GetIterator();
                this.twoPhase = null;
                this.matchCost = 0F;
            }
            else
            {
                this.approximation = twoPhase.Approximation;
                this.twoPhase = twoPhase;
                this.matchCost = twoPhase.MatchCost;
            }

            this.cost = approximation.Cost;
            this.sidewaysLeafCollector = sidewaysLeafCollector;
        }
    }
}
