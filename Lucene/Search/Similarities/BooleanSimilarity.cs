using J2N;

namespace Lucene.Search.Similarities;

public class BooleanSimilarity : Similarity
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    public BooleanSimilarity()
    {
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return new BooleanWeight(boost);
    }

    private class BooleanWeight : Lucene.Search.Similarities.Similarity.SimScorer
    {
        internal readonly float boost;
        internal BooleanWeight(float boost)
        {
            this.boost = boost;
        }

        public override float Score(float freq, long norm)
        {
            return boost;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            Explanation queryBoostExpl = Explanation.Match(boost, "boost, query boost");
            return Explanation.Match(queryBoostExpl.GetValue(), "score(" + GetType().GetSimpleName() + "), computed from:", queryBoostExpl);
        }
    }
}
