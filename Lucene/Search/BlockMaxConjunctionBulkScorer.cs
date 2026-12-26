using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// BulkScorer implementation of <see cref="BlockMaxConjunctionScorer"/> that focuses on top-level
/// conjunctions over clauses that do not have two-phase iterators. Use a <see cref="Lucene.Search.Weight.DefaultBulkScorer"/>
/// around a <see cref="BlockMaxConjunctionScorer"/> if you need two-phase support. Another difference with
/// <see cref="BlockMaxConjunctionScorer"/> is that this scorer computes scores on the fly in order to be
/// able to skip evaluating more clauses if the total score would be under the minimum competitive
/// score anyway. This generally works well because computing a score is cheaper than decoding a
/// block of postings.
/// </summary>
internal sealed class BlockMaxConjunctionBulkScorer : BulkScorer
{
    private static readonly int MaxWindowSize = 65536;
    private readonly Scorer[] scorers;
    private readonly Scorable[] scorables;
    private readonly DocIdSetIterator[] iterators;
    private readonly DocIdSetIterator lead;
    private readonly SimpleScorable scorable = new SimpleScorable();
    private readonly double[] sumOfOtherClauses;
    private readonly int maxDoc;
    // Whether the words are looked up and scored many documents at a time. Then that is quicker from the beginning, where Java first takes the documents that
    // have all words one by one, until there are enough hits
    private readonly bool byBlock;
    private readonly DocAndFloatFeatureBuffer docAndScoreBuffer = new DocAndFloatFeatureBuffer();
    private readonly DocAndScoreAccBuffer docAndScoreAccBuffer = new DocAndScoreAccBuffer();
    internal BlockMaxConjunctionBulkScorer(int maxDoc, IList<Scorer> scorers)
    {
        if (scorers.Count <= 1)
        {
            throw new ArgumentException("Expected 2 or more scorers, got " + scorers.Count);
        }

        this.scorers = scorers.ToArray();
        Arrays.Sort(this.scorers, Comparator.ComparingLong<Scorer>((scorer) => scorer.GetIterator().Cost));
        this.scorables = Arrays.Stream(this.scorers).Map(ScorerUtil.LikelyTermScorer).ToArray();
        this.iterators = Arrays.Stream(this.scorers).Map(v => v.GetIterator()).Map(ScorerUtil.LikelyImpactsEnum).ToArray();
        lead = iterators[0];
        this.sumOfOtherClauses = new double[this.scorers.Length];
        Arrays.Fill(sumOfOtherClauses, double.PositiveInfinity);
        this.maxDoc = maxDoc;
        byBlock = true;
        for (int i = 1; i < iterators.Length; i++)
        {
            byBlock &= scorables[i] is TermScorer word && word.CanAddScores(iterators[i]);
        }
    }

    private float ComputeMaxScore(int windowMin, int windowMax)
    {
        for (int i = 0; i < scorers.Length; ++i)
        {
            scorers[i].AdvanceShallow(windowMin);
        }

        double maxWindowScore = 0;
        for (int i = 0; i < scorers.Length; ++i)
        {
            float maxClauseScore = scorers[i].GetMaxScore(windowMax);
            sumOfOtherClauses[i] = maxClauseScore;
            maxWindowScore += maxClauseScore;
        }

        for (int i = sumOfOtherClauses.Length - 2; i >= 0; --i)
        {
            sumOfOtherClauses[i] += sumOfOtherClauses[i + 1];
        }

        return (float)maxWindowScore;
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        max = Math.Min(max, maxDoc);
        collector.SetScorer(scorable);
        int windowMin = Math.Max(lead.DocID, min);
        if (scorable.minCompetitiveScore == 0 && !byBlock)
        {
            windowMin = ScoreDocFirstUntilDynamicPruning(collector, acceptDocs, min, max);
        }

        while (windowMin < max)
        {
            // Use impacts of the least costly scorer to compute windows
            // NOTE: windowMax is inclusive
            int windowMax = Math.Min(scorers[0].AdvanceShallow(windowMin), max - 1);
            // Ensure the scoring window not too big, this especially works for the default implementation
            // of `Scorer#advanceShallow` which may return `DocIdSetIterator#NoMoreDocs`.
            windowMax = MathUtil.UnsignedMin(windowMax, windowMin + MaxWindowSize);
            float maxWindowScore = ComputeMaxScore(windowMin, windowMax);
            ScoreWindowScoreFirst(collector, acceptDocs, windowMin, windowMax + 1, maxWindowScore);
            windowMin = Math.Max(lead.DocID, windowMax + 1);
        }

        return windowMin >= maxDoc ? DocIdSetIterator.NoMoreDocs : windowMin;
    }

    /// <summary>
    /// Score a window of doc IDs by first finding agreement between all iterators and only then
    /// compute scores and call the collector until dynamic pruning kicks in.
    /// </summary>
    private int ScoreDocFirstUntilDynamicPruning(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        int doc = lead.DocID;
        if (doc < min)
        {
            doc = lead.Advance(min);
        }

        while (doc < max)
        {
            if (acceptDocs == null || acceptDocs[doc])
            {
                for (int i = 1; i < iterators.Length; ++i)
                {
                    DocIdSetIterator iterator = iterators[i];
                    int otherDoc = iterator.DocID;
                    if (otherDoc < doc)
                    {
                        otherDoc = iterator.Advance(doc);
                    }

                    if (doc != otherDoc)
                    {
                        doc = lead.Advance(otherDoc);
                        goto continueOuter;
                    }
                }

                double score = 0;
                foreach (Scorable scorable in scorables)
                {
                    score += scorable.Score();
                }

                scorable.score = (float)score;
                collector.Collect(doc);
                if (scorable.minCompetitiveScore > 0)
                {
                    return lead.NextDoc();
                }
            }

            doc = lead.NextDoc();
        continueOuter:;
        }

        return doc;
    }

    /// <summary>
    /// Score a window of doc IDs by computing matches and scores on the lead costly clause, then
    /// iterate other clauses one by one to remove documents that do not match and increase the global
    /// score by the score of the current clause. This is often faster when a minimum competitive score
    /// is set, as score computations can be more efficient (e.g. thanks to vectorization) and because
    /// we can skip advancing other clauses if the global score so far is not high enough for a doc to
    /// have a chance of being competitive.
    /// </summary>
    private void ScoreWindowScoreFirst(ILeafCollector collector, IBits acceptDocs, int min, int max, float maxWindowScore)
    {
        if (maxWindowScore < scorable.minCompetitiveScore)
        {
            // no hits are competitive
            return;
        }

        if (lead.DocID < min)
        {
            lead.Advance(min);
        }

        if (lead.DocID >= max)
        {
            return;
        }

        for (scorers[0].NextDocsAndScores(max, acceptDocs, docAndScoreBuffer); docAndScoreBuffer.Size > 0; scorers[0].NextDocsAndScores(max, acceptDocs, docAndScoreBuffer))
        {
            docAndScoreAccBuffer.CopyFrom(docAndScoreBuffer);
            for (int i = 1; i < scorers.Length; ++i)
            {
                double sumOfOtherClause = sumOfOtherClauses[i];
                if (sumOfOtherClause != sumOfOtherClauses[i - 1])
                {
                    // two equal consecutive values mean that the first clause always returns a score of zero,
                    // so we don't need to filter hits by score again.
                    ScorerUtil.FilterCompetitiveHits(docAndScoreAccBuffer, sumOfOtherClause, scorable.minCompetitiveScore, scorers.Length);
                }

                ScorerUtil.ApplyRequiredClause(docAndScoreAccBuffer, iterators[i], scorables[i]);
            }

            for (int i = 0; i < docAndScoreAccBuffer.Size; ++i)
            {
                scorable.score = (float)docAndScoreAccBuffer.Scores[i];
                collector.Collect(docAndScoreAccBuffer.Docs[i]);
            }
        }

        int maxOtherDoc = -1;
        for (int i = 1; i < iterators.Length; ++i)
        {
            maxOtherDoc = Math.Max(iterators[i].DocID, maxOtherDoc);
        }

        if (lead.DocID < maxOtherDoc)
        {
            lead.Advance(maxOtherDoc);
        }
    }

    public override long Cost => lead.Cost;
}
