namespace Lucene.Search;

/// <summary>
/// Scorer for conjunctions, sets of queries, all of which are required.
/// </summary>
internal class ConjunctionScorer : Scorer
{
    internal readonly DocIdSetIterator disi;
    internal readonly Scorer[] scorers;
    private readonly TermScorer onlyScorer;
    internal readonly ICollection<Scorer> required;
    /// <summary>
    /// Create a new <see cref="ConjunctionScorer"/>, note that <c>scorers</c> must be a subset of <c>required</c>.
    /// </summary>
    internal ConjunctionScorer(ICollection<Scorer> required, ICollection<Scorer> scorers)
    {
        if (Asserts.Enabled && !required.ContainsAll(scorers))
            throw new InvalidOperationException("required.ContainsAll(scorers)");
        this.disi = ConjunctionUtils.IntersectScorers(required);
        this.scorers = scorers.ToArray();
        onlyScorer = this.scorers.Length == 1 ? this.scorers[0] as TermScorer : null;
        this.required = required;
    }

    public override TwoPhaseIterator GetTwoPhaseIterator()
    {
        return Search.TwoPhaseIterator.Unwrap(disi);
    }

    public override DocIdSetIterator GetIterator()
    {
        return disi;
    }

    public override int DocID => disi.DocID;

    public override float Score()
    {
        // A word with its filters is the usual case, and has nothing to add up. .NET would save registers for the loop and the calls in it all the same.
        return onlyScorer != null ? onlyScorer.Score() : SumOfScores();
    }

    private float SumOfScores()
    {
        double sum = 0.0D;
        foreach (Scorer scorer in scorers)
        {
            sum += scorer.Score();
        }

        return (float)sum;
    }

    public override float GetMaxScore(int upTo)
    {
        double maxScore = 0;
        foreach (Scorer s in scorers)
        {
            if (s.DocID <= upTo)
            {
                maxScore += s.GetMaxScore(upTo);
            }
        }

        return (float)maxScore;
    }

    public override int AdvanceShallow(int target)
    {
        if (scorers.Length == 1)
        {
            return scorers[0].AdvanceShallow(target);
        }

        foreach (Scorer scorer in scorers)
        {
            scorer.AdvanceShallow(target);
        }

        return base.AdvanceShallow(target);
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        // This scorer is only used for TopScores when there is a single scoring clause
        if (scorers.Length == 1)
        {
            scorers[0].SetMinCompetitiveScore(minScore);
        }
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List<ChildScorable>();
        foreach (Scorer scorer in required)
        {
            children.Add(new ChildScorable(scorer, "MUST"));
        }

        return children;
    }

    internal sealed class DocsAndFreqs
    {
        internal readonly long cost;
        internal readonly DocIdSetIterator iterator;
        internal int doc = -1;
        internal DocsAndFreqs(DocIdSetIterator iterator)
        {
            this.iterator = iterator;
            this.cost = iterator.Cost;
        }
    }
}
