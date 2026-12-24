namespace Lucene.Search;

/// <summary>
/// The Indri implementation of a disjunction scorer which stores the subscorers for the child
/// queries. The score and smoothingScore methods use the list of all subscorers and not just the
/// matches so that a smoothingScore can be calculated if there is not an exact match.
/// </summary>
public abstract class IndriDisjunctionScorer : IndriScorer
{
    private readonly IList<Scorer> subScorersList;
    private readonly DocIdSetIterator approximation;
    protected IndriDisjunctionScorer(IList<Scorer> subScorersList, ScoreMode scoreMode, float boost) : base(boost)
    {
        this.subScorersList = subScorersList;
        IList<DisiWrapper> wrappers = new List<DisiWrapper>();
        foreach (Scorer scorer in subScorersList)
        {
            DisiWrapper w = new DisiWrapper(scorer, false);
            wrappers.Add(w);
        }

        this.approximation = new DisjunctionDISIApproximation(wrappers, long.MaxValue);
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return approximation;
    }

    public override float GetMaxScore(int upTo)
    {
        return 0;
    }

    public virtual IList<Scorer> GetSubMatches()
    {
        return subScorersList;
    }

    internal abstract float Score(IList<Scorer> subScorers);
    public abstract float SmoothingScore(IList<Scorer> subScorers, int docId);
    public override float Score()
    {
        return Score(GetSubMatches());
    }

    public override float SmoothingScore(int docId)
    {
        return SmoothingScore(GetSubMatches(), docId);
    }

    public override int DocID()
    {
        return approximation.DocID();
    }
}
