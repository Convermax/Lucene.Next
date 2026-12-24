namespace Lucene.Search;

/// <summary>
/// The Indri parent scorer that stores the boost so that IndriScorers can use the boost outside of
/// the term.
/// </summary>
public abstract class IndriScorer : Scorer
{
    private float boost;
    protected IndriScorer(float boost)
    {
        this.boost = boost;
    }

    public abstract override DocIdSetIterator GetEnumerator();
    public abstract override float GetMaxScore(int upTo);
    public abstract override float Score();
    public abstract override float SmoothingScore(int docId);
    public abstract override int DocID();
    public virtual float GetBoost()
    {
        return this.boost;
    }
}
