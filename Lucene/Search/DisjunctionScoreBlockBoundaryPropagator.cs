namespace Lucene.Search;

/// <summary>
/// A helper to propagate block boundaries for disjunctions. Because a disjunction matches if any of
/// its sub clauses matches, it is tempting to return the minimum block boundary across all clauses.
/// The problem is that it might then make the query slow when the minimum competitive score is high
/// and low-scoring clauses don't drive iteration anymore. So this class computes block boundaries
/// only across clauses whose maximum score is greater than or equal to the minimum competitive
/// score, or the maximum scoring clause if there is no such clause.
/// </summary>
internal sealed class DisjunctionScoreBlockBoundaryPropagator
{
    private static readonly IComparer<Scorer> MAX_SCORE_COMPARATOR = Comparator.Comparing((Scorer s) =>
    {
        try
        {
            return s.GetMaxScore(DocIdSetIterator.NO_MORE_DOCS);
        }
        catch (IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }
    }).ThenComparing(WrapperUtils.Create<Scorer>((Scorer s) => s.GetEnumerator().Cost()));
    private readonly Scorer[] scorers;
    private readonly float[] maxScores;
    private int leadIndex = 0;
    internal DisjunctionScoreBlockBoundaryPropagator(ICollection<Scorer> scorers)
    {
        this.scorers = scorers.ToArray();
        foreach (Scorer scorer in this.scorers)
        {
            scorer.AdvanceShallow(0);
        }

        Arrays.Sort(this.scorers, MAX_SCORE_COMPARATOR);
        maxScores = new float[this.scorers.Length];
        for (int i = 0; i < this.scorers.Length; ++i)
        {
            maxScores[i] = this.scorers[i].GetMaxScore(DocIdSetIterator.NO_MORE_DOCS);
        }
    }

    /// <summary>
    /// See <see cref="Scorer.AdvanceShallow(int)"/>.
    /// </summary>
    internal int AdvanceShallow(int target)
    {
        // For scorers that are below the lead index, just propagate.
        for (int i = 0; i < leadIndex; ++i)
        {
            Scorer s = scorers[i];
            if (s.DocID() < target)
            {
                s.AdvanceShallow(target);
            }
        }

        // For scorers above the lead index, we take the minimum
        // boundary.
        Scorer leadScorer = scorers[leadIndex];
        int upTo = leadScorer.AdvanceShallow(Math.Max(leadScorer.DocID(), target));
        for (int i = leadIndex + 1; i < scorers.Length; ++i)
        {
            Scorer scorer = scorers[i];
            if (scorer.DocID() <= target)
            {
                upTo = Math.Min(scorer.AdvanceShallow(target), upTo);
            }
        }

        // If the maximum scoring clauses are beyond `target`, then we use their
        // docID as a boundary. It helps not consider them when computing the
        // maximum score and get a lower score upper bound.
        for (int i = scorers.Length - 1; i > leadIndex; --i)
        {
            Scorer scorer = scorers[i];
            if (scorer.DocID() > target)
            {
                upTo = Math.Min(upTo, scorer.DocID() - 1);
            }
            else
            {
                break;
            }
        }

        return upTo;
    }

    /// <summary>
    /// Set the minimum competitive score to filter out clauses that score less than this threshold.
    /// </summary>
    /// <remarks>See <c>Scorer.SetMinCompetitiveScore</c></remarks>
    internal void SetMinCompetitiveScore(float minScore)
    {
        // Update the lead index if necessary
        while (leadIndex < maxScores.Length - 1 && minScore > maxScores[leadIndex])
        {
            leadIndex++;
        }
    }
}
