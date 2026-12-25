using Lucene.Index;
using Lucene.Search.Similarities;

namespace Lucene.Search;

/// <summary>
/// Expert: Weight class for phrase matching
/// </summary>
public abstract class PhraseWeight : Weight
{
    internal readonly ScoreMode scoreMode;
    internal Similarity.SimScorer stats;
    internal Similarity similarity;
    internal readonly string field;
    private readonly IndexSearcher searcher;

    /// <summary>
    /// Expert: Creates PhraseWeight instance
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected PhraseWeight(Query query, string field, IndexSearcher searcher, ScoreMode scoreMode) : base(query)
    {
        this.scoreMode = scoreMode;
        this.field = field;
        this.searcher = searcher;
    }

    protected void Init()
    {
        this.similarity = searcher.GetSimilarity();
        Similarity.SimScorer stats = GetStats(searcher);
        if (stats == null)
        {
            // Means no terms or scores are not needed
            stats = new AnonymousSimScorer();
        }

        this.stats = stats;
    }

    private sealed class AnonymousSimScorer : Similarity.SimScorer
    {
        public override float Score(float freq, long norm)
        {
            return 1;
        }
    }

    protected abstract Similarity.SimScorer GetStats(IndexSearcher searcher);
    protected abstract PhraseMatcher GetPhraseMatcher(LeafReaderContext context, Similarity.SimScorer scorer, bool exposeOffsets);
    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        PhraseMatcher matcher = GetPhraseMatcher(context, stats, false);
        if (matcher == null)
            return null;
        NumericDocValues norms = scoreMode.NeedsScores() ? context.Reader().GetNormValues(field) : null;
        var scorer = new PhraseScorer(matcher, scoreMode, stats, norms);
        return new DefaultScorerSupplier(scorer);
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        PhraseMatcher matcher = GetPhraseMatcher(context, stats, false);
        if (matcher == null || matcher.Approximation().Advance(doc) != doc)
        {
            return Explanation.NoMatch("no matching terms");
        }

        matcher.ResetPositions();
        if (matcher.NextMatch() == false)
        {
            return Explanation.NoMatch("no matching phrase");
        }

        float freq = matcher.SloppyWeight();
        while (matcher.NextMatch())
        {
            freq += matcher.SloppyWeight();
        }

        Explanation freqExplanation = Explanation.Match(freq, "phraseFreq=" + JavaText.Format(freq));
        NumericDocValues norms = scoreMode.NeedsScores() ? context.Reader().GetNormValues(field) : null;
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(doc))
        {
            norm = norms.LongValue();
        }

        Explanation scoreExplanation = stats.Explain(freqExplanation, norm);
        return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
    }

    public override IMatches Matches(LeafReaderContext context, int doc)
    {
        return MatchesUtils.ForField(field, () =>
        {
            PhraseMatcher matcher = GetPhraseMatcher(context, stats, true);
            if (matcher == null || matcher.Approximation().Advance(doc) != doc)
            {
                return null;
            }

            matcher.ResetPositions();
            if (matcher.NextMatch() == false)
            {
                return null;
            }

            return new AnonymousMatchesIterator(this, matcher);
        });
    }

    private sealed class AnonymousMatchesIterator : IMatchesIterator
    {
        internal bool started = false;
        public bool Next()
        {
            if (started == false)
            {
                return started = true;
            }

            return matcher.NextMatch();
        }

        public int StartPosition()
        {
            return matcher.StartPosition();
        }

        public int EndPosition()
        {
            return matcher.EndPosition();
        }

        public int StartOffset()
        {
            return matcher.StartOffset();
        }

        public int EndOffset()
        {
            return matcher.EndOffset();
        }

        public IMatchesIterator GetSubMatches()
        {
            // phrases are treated as leaves
            return null;
        }

        public Query GetQuery()
        {
            return this.pclass.GetQuery();
        }

        private readonly PhraseMatcher matcher;
        public AnonymousMatchesIterator(PhraseWeight pclass, PhraseMatcher matcher)
        {
            this.matcher = matcher;
            this.pclass = pclass;
        }

        private readonly PhraseWeight pclass;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }
}
