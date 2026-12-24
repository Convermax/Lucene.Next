namespace Lucene.Search.Similarities;

/// <summary>
/// Simple similarity that gives terms a score that is equal to their query boost. This similarity is
/// typically used with disabled norms since neither document statistics nor index statistics are
/// used for scoring. That said, if norms are enabled, they will be computed the same way as <see cref="SimilarityBase"/> and <see cref="BM25Similarity"/> with discounted overlaps so that the <see cref="Similarity"/> can be changed after the index has been
/// created.
/// </summary>
public class BooleanSimilarity : Similarity
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    public BooleanSimilarity()
    {
    }

    public override Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return new BooleanWeight(boost);
    }

    private class BooleanWeight : Similarity.SimScorer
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
