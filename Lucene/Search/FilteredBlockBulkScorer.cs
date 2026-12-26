using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// One word that scores, and filters, when only the best hits are wanted. Java has no such class: there the word and its filters take turns to
/// advance to the document of the other, one call each, and every match is scored alone. Here the filters fill a window of bits, and the word
/// scores those documents of its next block that are in it.
/// </summary>
internal sealed class FilteredBlockBulkScorer : BulkScorer
{
    private const int WindowSize = 1 << 12;
    // From how many postings of the word for each match of the filter on it is better to advance than to go through all of them
    private const int SparseFilter = 32;

    private readonly TermScorer scorer;
    private readonly DocIdSetIterator iterator;
    private readonly Scorer[] filters;
    private readonly DocIdSetIterator[] approximations;
    private readonly TwoPhaseIterator[] twoPhases;
    private readonly int maxDoc;
    private readonly SimpleScorable scorable = new SimpleScorable();
    private readonly DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
    private readonly WindowBits window = new WindowBits();
    private FixedBitSet clauseMatches;

    private FilteredBlockBulkScorer(TermScorer scorer, IList<Scorer> filters, int maxDoc)
    {
        this.scorer = scorer;
        iterator = scorer.GetIterator();
        this.maxDoc = maxDoc;
        // those that need no second look come first, and the cheapest of each kind
        this.filters = [.. filters.OrderBy(filter => filter.GetTwoPhaseIterator() != null).ThenBy(filter => filter.GetIterator().Cost)];
        twoPhases = Array.ConvertAll(this.filters, filter => filter.GetTwoPhaseIterator());
        approximations = [.. this.filters.Zip(twoPhases, (filter, twoPhase) => twoPhase != null ? twoPhase.Approximation : filter.GetIterator())];
    }

    /// <returns>null if another scorer is better</returns>
    internal static BulkScorer Of(IList<Scorer> scoring, IList<Scorer> filters, long filterCost, int maxDoc)
    {
        return scoring.Count == 1 && filters.Count > 0 && scoring[0] is TermScorer scorer && filterCost >= scorer.GetIterator().Cost / SparseFilter
            ? new FilteredBlockBulkScorer(scorer, filters, maxDoc)
            : null;
    }

    public override long Cost => Math.Min(iterator.Cost, approximations[0].Cost);

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        if (collector.GetCompetitiveIterator() != null)
        {
            return new Weight.DefaultBulkScorer(new ConjunctionScorer([.. filters, scorer], [scorer])).Score(collector, acceptDocs, min, max);
        }

        max = Math.Min(max, maxDoc);
        collector.SetScorer(scorable);
        scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
        int doc = scorer.DocID;
        if (doc < min)
        {
            doc = iterator.Advance(min);
        }

        while (doc < max)
        {
            int windowMax = (int)Math.Min(max, doc + (long)WindowSize), next = FillWindow(doc, windowMax);
            if (next > doc)
            {
                // nothing before the next match of a filter
                doc = iterator.Advance(next);
                continue;
            }

            acceptDocs?.ApplyMask(window.Bits, doc);
            window.Offset = doc;
            for (scorer.NextDocsAndScores(windowMax, window, buffer); buffer.Size > 0; scorer.NextDocsAndScores(windowMax, window, buffer))
            {
                BatchScoreBulkScorer.Collect(collector, scorable, buffer);
                scorer.SetMinCompetitiveScore(scorable.minCompetitiveScore);
            }

            doc = scorer.DocID;
        }

        return doc >= maxDoc ? DocIdSetIterator.NoMoreDocs : doc;
    }

    /// <summary>
    /// Sets the bits of the documents that match all filters.
    /// </summary>
    /// <returns>the first document of the window, or a later one if nothing matches before it</returns>
    private int FillWindow(int min, int max)
    {
        foreach (DocIdSetIterator approximation in approximations)
        {
            int doc = approximation.DocID;
            if (doc < min)
            {
                doc = approximation.Advance(min);
            }

            if (doc >= max)
            {
                return doc;
            }
        }

        window.Bits.Clear();
        IntoBitSet(0, max, window.Bits, min);
        for (int i = 1; i < filters.Length; i++)
        {
            if (twoPhases[i] != null)
            {
                twoPhases[i].ApplyMask(max, window.Bits, min);
            }
            else
            {
                clauseMatches ??= new FixedBitSet(WindowSize);
                clauseMatches.Clear();
                IntoBitSet(i, max, clauseMatches, min);
                window.Bits.And(clauseMatches);
            }
        }

        return min;
    }

    private void IntoBitSet(int filter, int upTo, FixedBitSet bits, int offset)
    {
        if (twoPhases[filter] != null)
        {
            twoPhases[filter].IntoBitSet(upTo, bits, offset);
        }
        else
        {
            approximations[filter].IntoBitSet(upTo, bits, offset);
        }
    }

    /// <summary>
    /// The bits of a window, by document.
    /// </summary>
    internal sealed class WindowBits : IBits
    {
        internal readonly FixedBitSet Bits = new FixedBitSet(WindowSize);
        internal int Offset;

        public bool Get(int index) => Bits.Get(index - Offset);

        public int Length => Offset + Bits.Length;
    }
}
