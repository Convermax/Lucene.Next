using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A query wrapper that transforms the inner query's score into a calibrated probability via sigmoid
/// calibration: <c>P = sigmoid(alpha * (score - beta))</c>.
/// </para>
/// <para>
/// This implements the query-level Bayesian transform from "Bayesian BM25": the inner query
/// (typically a multi-term BooleanQuery with BM25Similarity) produces a raw score, and this wrapper
/// maps it to a probability in (0, 1) suitable for combination with other probability signals via
/// <see cref="LogOddsFusionQuery"/>.
/// </para>
/// <para>
/// The alpha parameter controls the sigmoid steepness (score sensitivity), and beta controls the
/// midpoint (decision boundary). These can be set manually or estimated from the score distribution
/// via <see cref="BayesianScoreEstimator"/>.
/// </para>
/// <para>
/// An optional base rate encodes the corpus-level prior probability that a random document is
/// relevant to a random query. When set, the posterior is computed in log-odds space: <c>sigmoid(alpha * (score - beta) + logit(baseRate))</c>. This shifts scores down for rare-relevance
/// corpora, improving calibration.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class BayesianScoreQuery : Query
{
    private readonly Query query;
    private readonly float alpha;
    private readonly float beta;
    private readonly float baseRate;
    private readonly float logitBaseRate;
    /// <summary>
    /// Creates a BayesianScoreQuery with base rate.
    /// </summary>
    /// <param name = "query">the inner query whose scores will be transformed</param>
    /// <param name = "alpha">sigmoid steepness (must be positive and finite)</param>
    /// <param name = "beta">sigmoid midpoint (must be finite)</param>
    /// <param name = "baseRate">corpus-level relevance prior in (0, 1), or 0 to disable. When positive, adds
    ///     logit(baseRate) to the log-odds before sigmoid, shifting scores to account for the rarity
    ///     of relevant documents.</param>
    public BayesianScoreQuery(Query query, float alpha, float beta, float baseRate)
    {
        this.query = Objects.RequireNonNull(query);
        if (float.IsFinite(alpha) == false || alpha <= 0)
        {
            throw new ArgumentException("alpha must be a positive finite value, got " + alpha);
        }

        if (float.IsFinite(beta) == false)
        {
            throw new ArgumentException("beta must be a finite value, got " + beta);
        }

        if (baseRate < 0 || baseRate >= 1)
        {
            throw new ArgumentException("baseRate must be in [0, 1), got " + baseRate);
        }

        this.alpha = alpha;
        this.beta = beta;
        this.baseRate = baseRate;
        if (baseRate > 0)
        {
            this.logitBaseRate = (float)Math.Log(baseRate / (1.0 - baseRate));
        }
        else
        {
            this.logitBaseRate = 0F;
        }
    }

    /// <summary>
    /// Creates a BayesianScoreQuery without base rate.
    /// </summary>
    /// <param name = "query">the inner query whose scores will be transformed</param>
    /// <param name = "alpha">sigmoid steepness (must be positive and finite)</param>
    /// <param name = "beta">sigmoid midpoint (must be finite)</param>
    public BayesianScoreQuery(Query query, float alpha, float beta) : this(query, alpha, beta, 0F)
    {
    }

    /// <summary>
    /// Returns the wrapped query.
    /// </summary>
    public Query GetQuery()
    {
        return query;
    }

    /// <summary>
    /// Returns the sigmoid steepness parameter.
    /// </summary>
    public float GetAlpha()
    {
        return alpha;
    }

    /// <summary>
    /// Returns the sigmoid midpoint parameter.
    /// </summary>
    public float GetBeta()
    {
        return beta;
    }

    /// <summary>
    /// Returns the base rate, or 0 if not set.
    /// </summary>
    public float GetBaseRate()
    {
        return baseRate;
    }

    internal static float Sigmoid(float x)
    {
        if (x >= 0)
        {
            return (float)(1.0 / (1.0 + Math.Exp(-x)));
        }
        else
        {
            double expX = Math.Exp(x);
            return (float)(expX / (1.0 + expX));
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight innerWeight = query.CreateWeight(searcher, scoreMode, boost);
        if (scoreMode.NeedsScores() == false)
        {
            return innerWeight;
        }

        return new BayesianScoreWeight(this, innerWeight, this);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        if (rewritten is MatchNoDocsQuery)
        {
            return rewritten;
        }

        if (rewritten != query)
        {
            return new BayesianScoreQuery(rewritten, alpha, beta, baseRate);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override string ToString(string field)
    {
        string @base = "BayesianScore(" + query.ToString(field) + ", alpha=" + JavaText.Format(alpha) + ", beta=" + JavaText.Format(beta);
        if (baseRate > 0)
        {
            @base += ", baseRate=" + JavaText.Format(baseRate);
        }

        return @base + ")";
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((BayesianScoreQuery)other);
    }

    private bool EqualsTo(BayesianScoreQuery other)
    {
        return query.Equals(other.query) && FloatUtils.FloatToIntBits(alpha) == FloatUtils.FloatToIntBits(other.alpha) && FloatUtils.FloatToIntBits(beta) == FloatUtils.FloatToIntBits(other.beta) && FloatUtils.FloatToIntBits(baseRate) == FloatUtils.FloatToIntBits(other.baseRate);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + query.GetHashCode();
        h = 31 * h + FloatUtils.FloatToIntBits(alpha);
        h = 31 * h + FloatUtils.FloatToIntBits(beta);
        h = 31 * h + FloatUtils.FloatToIntBits(baseRate);
        return h;
    }

    private class BayesianScoreWeight : Weight
    {
        private readonly Weight innerWeight;
        internal BayesianScoreWeight(Query query, Weight innerWeight, BayesianScoreQuery pclass) : base(query)
        {
            this.pclass = pclass;
            this.innerWeight = innerWeight;
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            return innerWeight.Matches(context, doc);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Explanation innerExpl = innerWeight.Explain(context, doc);
            if (innerExpl.IsMatch() == false)
            {
                return innerExpl;
            }

            float innerScore = innerExpl.GetValue().FloatValue();
            float logOdds = this.pclass.alpha * (innerScore - this.pclass.beta) + this.pclass.logitBaseRate;
            float transformed = Sigmoid(logOdds);
            if (this.pclass.baseRate > 0)
            {
                return Explanation.Match(transformed, "sigmoid calibration with base rate, computed as" + " sigmoid(alpha * (score - beta) + logit(baseRate)) from:", innerExpl, Explanation.Match(this.pclass.alpha, "alpha, sigmoid steepness"), Explanation.Match(this.pclass.beta, "beta, sigmoid midpoint"), Explanation.Match(this.pclass.baseRate, "baseRate, corpus-level relevance prior"));
            }

            return Explanation.Match(transformed, "sigmoid calibration, computed as sigmoid(alpha * (score - beta)) from:", innerExpl, Explanation.Match(this.pclass.alpha, "alpha, sigmoid steepness"), Explanation.Match(this.pclass.beta, "beta, sigmoid midpoint"));
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier innerSupplier = innerWeight.ScorerSupplier(context);
            if (innerSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(innerSupplier, this.pclass);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                Scorer innerScorer = innerSupplier[leadCost];
                return new BayesianScoreScorer(innerScorer, this.pclass);
            }

            public override long Cost()
            {
                return innerSupplier.Cost();
            }

            public override void SetTopLevelScoringClause()
            {
                innerSupplier.SetTopLevelScoringClause();
            }

            private readonly ScorerSupplier innerSupplier;
            private readonly BayesianScoreQuery pclass;
            public AnonymousScorerSupplier(ScorerSupplier innerSupplier, BayesianScoreQuery pclass)
            {
                this.innerSupplier = innerSupplier;
                this.pclass = pclass;
            }
        }

        public override int Count(LeafReaderContext context)
        {
            return innerWeight.Count(context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return innerWeight.IsCacheable(ctx);
        }

        private readonly BayesianScoreQuery pclass;
    }

    private class BayesianScoreScorer : FilterScorer
    {
        internal BayesianScoreScorer(Scorer @in, BayesianScoreQuery pclass) : base(@in)
        {
            this.pclass = pclass;
        }

        public override float Score()
        {
            float innerScore = @in.Score();
            return Sigmoid(this.pclass.alpha * (innerScore - this.pclass.beta) + this.pclass.logitBaseRate);
        }

        public override int AdvanceShallow(int target)
        {
            return @in.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            float innerMax = @in.GetMaxScore(upTo);
            // sigmoid is monotone, so max(sigmoid(f(x))) = sigmoid(max(f(x)))
            return Sigmoid(this.pclass.alpha * (innerMax - this.pclass.beta) + this.pclass.logitBaseRate);
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            // Invert the sigmoid to get the minimum inner score needed:
            // minScore = sigmoid(alpha * (innerScore - beta) + logitBaseRate)
            // => alpha * (innerScore - beta) + logitBaseRate = logit(minScore)
            // => innerScore = (logit(minScore) - logitBaseRate) / alpha + beta
            if (minScore > 0F && minScore < 1F)
            {
                float clamped = Math.Max(1E-7F, Math.Min(1F - 1E-7F, minScore));
                float logitMin = (float)Math.Log(clamped / (1F - clamped));
                float innerMin = (logitMin - this.pclass.logitBaseRate) / this.pclass.alpha + this.pclass.beta;
                @in.SetMinCompetitiveScore(Math.Max(0F, innerMin));
            }
        }

        private readonly BayesianScoreQuery pclass;
    }
}
