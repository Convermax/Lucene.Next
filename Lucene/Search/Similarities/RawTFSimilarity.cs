namespace Lucene.Search.Similarities;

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

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        return new AnonymousLuceneSearchSimilaritiesSimilaritySimScorer(boost);
    }

    private sealed class AnonymousLuceneSearchSimilaritiesSimilaritySimScorer : Lucene.Search.Similarities.Similarity.SimScorer
    {
        public override float Score(float freq, long norm)
        {
            return boost * freq;
        }

        private readonly float boost;
        public AnonymousLuceneSearchSimilaritiesSimilaritySimScorer(float boost)
        {
            this.boost = boost;
        }
    }
}
