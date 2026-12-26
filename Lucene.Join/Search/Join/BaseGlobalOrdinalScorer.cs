using Lucene.Index;

namespace Lucene.Search.Join;

internal abstract class BaseGlobalOrdinalScorer : Scorer
{
    internal readonly SortedDocValues values;
    internal readonly DocIdSetIterator approximation;
    internal readonly float boost;

    internal float score;

    public BaseGlobalOrdinalScorer(SortedDocValues values, DocIdSetIterator approximationScorer, float boost)
    {
        this.values = values;
        this.approximation = approximationScorer;
        this.boost = boost;
    }

    public override float Score()
    {
        return score * boost;
    }

    public override float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    public override int DocID => approximation.DocID;

    public override DocIdSetIterator GetIterator()
    {
        return TwoPhaseIterator.AsDocIdSetIterator(GetTwoPhaseIterator());
    }

    public override TwoPhaseIterator GetTwoPhaseIterator()
    {
        return CreateTwoPhaseIterator(approximation);
    }

    protected abstract TwoPhaseIterator CreateTwoPhaseIterator(DocIdSetIterator approximation);
}
