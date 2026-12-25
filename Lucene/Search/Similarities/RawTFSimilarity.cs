namespace Lucene.Search.Similarities;

/// <summary>
/// Similarity that returns the raw TF as score.
/// </summary>
public class RawTFSimilarity : Similarity
{
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public RawTFSimilarity() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public RawTFSimilarity(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return new AnonymousSimScorer(boost);
    }

    private sealed class AnonymousSimScorer : Similarity.SimScorer
    {
        public override float Score(float freq, long norm)
        {
            return boost * freq;
        }

        private readonly float boost;
        public AnonymousSimScorer(float boost)
        {
            this.boost = boost;
        }
    }
}
