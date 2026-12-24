using Lucene.Index;

namespace Lucene.Search.Similarities;

/// <summary>
/// Implements the CombSUM method for combining evidence from multiple similarity values described
/// in: Joseph A. Shaw, Edward A. Fox. In Text REtrieval Conference (1993), pp. 243-252
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class MultiSimilarity : Similarity
{
    /// <summary>
    /// the sub-similarities used to create the combined score
    /// </summary>
    protected readonly Similarity[] sims;
    /// <summary>
    /// Creates a MultiSimilarity which will sum the scores of the provided <c>sims</c>.
    /// </summary>
    public MultiSimilarity(Similarity[] sims)
    {
        this.sims = sims;
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        return sims[0].ComputeNorm(state);
    }

    public override Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        Similarity.SimScorer[] subScorers = new Similarity.SimScorer[sims.Length];
        for (int i = 0; i < subScorers.Length; i++)
        {
            subScorers[i] = sims[i].Scorer(boost, fieldStats, termStats);
        }

        return new MultiSimScorer(subScorers);
    }

    internal class MultiSimScorer : Similarity.SimScorer
    {
        private readonly Similarity.SimScorer[] subScorers;
        internal MultiSimScorer(Similarity.SimScorer[] subScorers)
        {
            this.subScorers = subScorers;
        }

        public override float Score(float freq, long norm)
        {
            double sum = 0D;
            foreach (Similarity.SimScorer subScorer in subScorers)
            {
                sum += subScorer.Score(freq, norm);
            }

            return (float)sum;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            IList<Explanation> subs = new List<Explanation>();
            foreach (Similarity.SimScorer subScorer in subScorers)
            {
                subs.Add(subScorer.Explain(freq, norm));
            }

            return Explanation.Match(Score(freq.GetValue().FloatValue(), norm), "sum of:", subs);
        }
    }
}
