namespace Lucene.Search;

/// <summary>
/// A <see cref="Scorer"/> which wraps another scorer and caches the score of the current document.
/// Successive calls to <c>Score()</c> will return the same result and will not invoke the wrapped
/// Scorer's score() method, unless the current document has changed.<br/>
/// This class might be useful due to the changes done to the <c>Collector</c> interface, in which
/// the score is not computed for a document by default, only if the collector requests it. Some
/// collectors may need to use the score in several places, however all they have in hand is a <see cref="Scorer"/> object, and might end up computing the score of a document more than once.
/// </summary>
public sealed class ScoreCachingWrappingScorer : Scorable
{
    private bool scoreIsCached;
    private float curScore;
    private readonly Scorable @in;
    /// <summary>
    /// Wrap the provided <see cref="ILeafCollector"/> so that scores are computed lazily and cached if
    /// accessed multiple times.
    /// </summary>
    public static ILeafCollector Wrap(ILeafCollector collector)
    {
        if (collector is ScoreCachingWrappingLeafCollector)
        {
            return collector;
        }

        return new ScoreCachingWrappingLeafCollector(collector);
    }

    private class ScoreCachingWrappingLeafCollector : FilterLeafCollector
    {
        internal ScoreCachingWrappingLeafCollector(ILeafCollector @in) : base(@in)
        {
        }

        private ScoreCachingWrappingScorer scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = new ScoreCachingWrappingScorer(scorer);
            base.SetScorer(this.scorer);
        }

        public override void Collect(int doc)
        {
            if (scorer != null)
            {
                // Invalidate cache when collecting a new doc
                scorer.scoreIsCached = false;
            }

            base.Collect(doc);
        }

        public virtual DocIdSetIterator GetCompetitiveIterator()
        {
            return @in.GetCompetitiveIterator();
        }
    }

    /// <summary>
    /// Creates a new instance by wrapping the given scorer.
    /// </summary>
    private ScoreCachingWrappingScorer(Scorable scorer)
    {
        this.@in = scorer;
    }

    public override float Score()
    {
        if (scoreIsCached == false)
        {
            curScore = @in.Score();
            scoreIsCached = true;
        }

        return curScore;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        @in.SetMinCompetitiveScore(minScore);
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        return Collections.Singleton(new ChildScorable(@in, "CACHED"));
    }
}
