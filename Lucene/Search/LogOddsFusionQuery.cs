using System.Collections;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A query that combines sub-query probability scores via log-odds fusion. Sub-queries are expected
/// to produce scores in (0, 1) representing probabilities (e.g., from <see cref="BayesianScoreQuery"/>
/// wrapping a BM25 query, or KNN cosine similarity).
/// </para>
/// <para>
/// The combination formula resolves the shrinkage problem of naive probabilistic AND by:
/// </para>
/// <list type="number">
/// <item><description>Converting each sub-score to log-odds: logit(p) = log(p / (1 - p))</description></item>
/// <item><description>Computing the mean log-odds across all clauses (non-matching contribute 0 = neutral)</description></item>
/// <item><description>Applying multiplicative confidence scaling: meanLogit * n^alpha</description></item>
/// <item><description>Converting back to probability via sigmoid</description></item>
/// </list>
/// <para>
/// The alpha parameter controls the confidence scaling exponent. The default alpha=0.5 implements
/// the sqrt(n) scaling law from "From Bayesian Inference to Neural Computation".
/// </para>
/// <para>
/// Optional per-signal weights enable weighted Log-OP (Logarithmic Opinion Pooling) where each
/// signal's log-odds contribution is scaled by its reliability weight. Weights must be non-negative
/// and sum to 1. When weights are provided, the scoring formula becomes: <c>sigmoid(n^alpha * sum(w_i * softplus(logit(p_i))))</c> instead of the uniform mean.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="LogOddsFusionScorer"/>
public sealed class LogOddsFusionQuery : Query, IEnumerable<Query>
{
    private readonly Multiset<Query> clauses = new Multiset<Query>();
    private readonly IList<Query> orderedClauses;
    private readonly float alpha;
    private readonly float[] signalWeights;
    private readonly float[] logitMin;
    private readonly float[] logitMax;
    /// <summary>
    /// Creates a new LogOddsFusionQuery with per-signal weights and optional logit normalization.
    /// </summary>
    /// <param name="clauses">the sub-queries to combine</param>
    /// <param name="alpha">confidence scaling exponent (0.5 = sqrt(n) law)</param>
    /// <param name="weights">per-signal weights (must be non-negative, finite, and sum to 1.0), or null for
    ///     uniform weighting</param>
    /// <param name="logitMin">per-signal logit lower bounds for normalization, or null to use softplus gating</param>
    /// <param name="logitMax">per-signal logit upper bounds for normalization, or null to use softplus gating</param>
    /// <exception cref="ArgumentException">if alpha is not in [0, 1], or weights/bounds are invalid</exception>
    public LogOddsFusionQuery(ICollection<Query> clauses, float alpha, float[] weights, float[] logitMin, float[] logitMax)
    {
        Objects.RequireNonNull(clauses, "Collection of Queries must not be null");
        if (float.IsNaN(alpha) || alpha < 0 || alpha > 1)
        {
            throw new ArgumentException("alpha must be in [0, 1], got " + alpha);
        }

        if (weights != null)
        {
            if (weights.Length != clauses.Count)
            {
                throw new ArgumentException("weights length " + weights.Length + " must equal clauses size " + clauses.Count);
            }

            float sum = 0;
            foreach (float w in weights)
            {
                if (float.IsFinite(w) == false || w < 0)
                {
                    throw new ArgumentException("weights must be non-negative and finite, got " + w);
                }

                sum += w;
            }

            if (Math.Abs(sum - 1.0F) > 1E-3F)
            {
                throw new ArgumentException("weights must sum to 1.0, got " + sum);
            }

            this.signalWeights = (float[])weights.Clone();
        }
        else
        {
            this.signalWeights = null;
        }

        if (logitMin != null && logitMax != null)
        {
            if (logitMin.Length != clauses.Count)
            {
                throw new ArgumentException("logitMin length " + logitMin.Length + " must equal clauses size " + clauses.Count);
            }

            if (logitMax.Length != clauses.Count)
            {
                throw new ArgumentException("logitMax length " + logitMax.Length + " must equal clauses size " + clauses.Count);
            }

            this.logitMin = (float[])logitMin.Clone();
            this.logitMax = (float[])logitMax.Clone();
        }
        else
        {
            this.logitMin = null;
            this.logitMax = null;
        }

        this.alpha = alpha;
        this.clauses.AddAll(clauses);
        this.orderedClauses = new List<Query>(clauses);
    }

    /// <summary>
    /// Creates a new LogOddsFusionQuery with per-signal weights (softplus gating, no normalization).
    /// </summary>
    /// <param name="clauses">the sub-queries to combine</param>
    /// <param name="alpha">confidence scaling exponent (0.5 = sqrt(n) law)</param>
    /// <param name="weights">per-signal weights, or null for uniform weighting</param>
    /// <exception cref="ArgumentException">if alpha is not in [0, 1], or weights are invalid</exception>
    public LogOddsFusionQuery(ICollection<Query> clauses, float alpha, float[] weights) : this(clauses, alpha, weights, null, null)
    {
    }

    /// <summary>
    /// Creates a new LogOddsFusionQuery with uniform weighting and softplus gating.
    /// </summary>
    /// <param name="clauses">the sub-queries to combine</param>
    /// <param name="alpha">confidence scaling exponent (0.5 = sqrt(n) law)</param>
    /// <exception cref="ArgumentException">if alpha is not in [0, 1]</exception>
    public LogOddsFusionQuery(ICollection<Query> clauses, float alpha) : this(clauses, alpha, null, null, null)
    {
    }

    /// <summary>
    /// Creates a new LogOddsFusionQuery with default alpha=0.5, uniform weighting, and softplus
    /// gating.
    /// </summary>
    /// <param name = "clauses">the sub-queries to combine</param>
    public LogOddsFusionQuery(ICollection<Query> clauses) : this(clauses, 0.5F, null, null, null)
    {
    }

    public IEnumerator<Query> GetEnumerator()
    {
        return GetClauses().GetEnumerator();
    }

    /// <summary>
    /// Returns the clauses.
    /// </summary>
    public ICollection<Query> GetClauses()
    {
        return Collections.UnmodifiableCollection(orderedClauses);
    }

    /// <summary>
    /// Returns the alpha (confidence scaling exponent).
    /// </summary>
    public float GetAlpha()
    {
        return alpha;
    }

    /// <summary>
    /// <para>
    /// Returns a copy of the per-signal weights, or null if uniform weighting is used.
    /// </para>
    /// <para>
    /// When non-null, the i-th element is the weight for the i-th clause in the order returned by
    /// <see cref="GetClauses()"/>.
    /// </para>
    /// </summary>
    public float[] GetWeights()
    {
        return signalWeights != null ? (float[])signalWeights.Clone() : null;
    }

    /// <summary>
    /// Weight for LogOddsFusionQuery.
    /// </summary>
    internal class LogOddsFusionWeight : Weight
    {
        protected readonly List<Weight> weights = new List<Weight>();
        private readonly ScoreMode scoreMode;
        public LogOddsFusionWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost, LogOddsFusionQuery pclass) : base(pclass)
        {
            this.pclass = pclass;
            foreach (Query clauseQuery in this.pclass.orderedClauses)
            {
                weights.Add(searcher.CreateWeight(clauseQuery, scoreMode, boost));
            }

            this.scoreMode = scoreMode;
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            IList<Matches> mis = new List<Matches>();
            foreach (Weight weight in weights)
            {
                Matches mi = weight.Matches(context, doc);
                if (mi != null)
                {
                    mis.Add(mi);
                }
            }

            return MatchesUtils.FromSubMatches(mis);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IList<ScorerSupplier> scorerSuppliers = new List<ScorerSupplier>();
            IList<float> activeWeightsList = this.pclass.signalWeights != null ? new List<float>() : null;
            IList<float> activeLogitMinList = this.pclass.logitMin != null ? new List<float>() : null;
            IList<float> activeLogitMaxList = this.pclass.logitMax != null ? new List<float>() : null;
            for (int i = 0; i < weights.Count; i++)
            {
                ScorerSupplier ss = weights[i].ScorerSupplier(context);
                if (ss != null)
                {
                    scorerSuppliers.Add(ss);
                    if (activeWeightsList != null)
                    {
                        activeWeightsList.Add(this.pclass.signalWeights[i]);
                    }

                    if (activeLogitMinList != null)
                    {
                        activeLogitMinList.Add(this.pclass.logitMin[i]);
                        activeLogitMaxList.Add(this.pclass.logitMax[i]);
                    }
                }
            }

            if (scorerSuppliers.IsEmpty())
            {
                return null;
            }
            else if (scorerSuppliers.Count == 1)
            {
                return scorerSuppliers[0];
            }
            else
            {
                int totalClauses = this.pclass.clauses.Count;
                float[] activeWeights = ToFloatArray(activeWeightsList);
                float[] activeMin = ToFloatArray(activeLogitMinList);
                float[] activeMax = ToFloatArray(activeLogitMaxList);
                return new AnonymousScorerSupplier(this, scorerSuppliers, totalClauses, activeWeights, activeMin, activeMax);
            }
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            private long cost = -1;
            public override Scorer Get(long leadCost)
            {
                IList<Scorer> scorers = new List<Scorer>();
                foreach (ScorerSupplier ss in scorerSuppliers)
                {
                    scorers.Add(ss[leadCost]);
                }

                return new LogOddsFusionScorer(scorers, totalClauses, this.pclass.pclass.alpha, activeWeights, activeMin, activeMax, this.pclass.scoreMode, leadCost);
            }

            public override long Cost()
            {
                if (cost == -1)
                {
                    long cost = 0;
                    foreach (ScorerSupplier ss in scorerSuppliers)
                    {
                        cost += ss.Cost();
                    }

                    this.cost = cost;
                }

                return cost;
            }

            public override void SetTopLevelScoringClause()
            {
                foreach (ScorerSupplier ss in scorerSuppliers)
                {
                    ss.SetTopLevelScoringClause();
                }
            }

            private readonly LogOddsFusionWeight pclass;
            private readonly IList<ScorerSupplier> scorerSuppliers;
            private readonly int totalClauses;
            private readonly float[] activeWeights;
            private readonly float[] activeMin;
            private readonly float[] activeMax;
            public AnonymousScorerSupplier(LogOddsFusionWeight pclass, IList<ScorerSupplier> scorerSuppliers, int totalClauses, float[] activeWeights, float[] activeMin, float[] activeMax)
            {
                this.pclass = pclass;
                this.scorerSuppliers = scorerSuppliers;
                this.totalClauses = totalClauses;
                this.activeWeights = activeWeights;
                this.activeMin = activeMin;
                this.activeMax = activeMax;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            if (weights.Count > AbstractMultiTermQueryConstantScoreWrapper<MultiTermQuery>.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD)
            {
                return false;
            }

            foreach (Weight w in weights)
            {
                if (w.IsCacheable(ctx) == false)
                    return false;
            }

            return true;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            bool match = false;
            IList<Explanation> subsOnMatch = new List<Explanation>();
            IList<Explanation> subsOnNoMatch = new List<Explanation>();
            double logitSum = 0;
            int totalClauses = weights.Count;
            for (int i = 0; i < weights.Count; i++)
            {
                Explanation e = weights[i].Explain(context, doc);
                if (e.IsMatch())
                {
                    match = true;
                    subsOnMatch.Add(e);
                    float subScore = e.GetValue().FloatValue();
                    float rawLogit = LogOddsFusionScorer.Logit(subScore);
                    float gated;
                    if (this.pclass.logitMin != null)
                    {
                        float range = this.pclass.logitMax[i] - this.pclass.logitMin[i];
                        gated = range > 0 ? Math.Clamp((rawLogit - this.pclass.logitMin[i]) / range, 0F, 1F) : 0.5F;
                    }
                    else
                    {
                        gated = LogOddsFusionScorer.Softplus(rawLogit);
                    }

                    if (this.pclass.signalWeights != null)
                    {
                        logitSum += this.pclass.signalWeights[i] * gated;
                    }
                    else
                    {
                        logitSum += gated;
                    }
                }
                else if (match == false)
                {
                    subsOnNoMatch.Add(e);
                }
            }

            if (match)
            {
                float scalingFactor = (float)Math.Pow(totalClauses, this.pclass.alpha);
                float scaledLogit = 0F;
                string description;
                if (this.pclass.signalWeights != null)
                {
                    scaledLogit = (float)logitSum * scalingFactor;
                    description = "weighted log-odds fusion, computed as sigmoid(weightedLogit * n^alpha) from:";
                }
                else
                {
                    scaledLogit = (float)(logitSum / totalClauses) * scalingFactor;
                    description = "log-odds fusion, computed as sigmoid(meanLogit * n^alpha) from:";
                }

                float score = LogOddsFusionScorer.Sigmoid(scaledLogit);
                return Explanation.Match(score, description, subsOnMatch);
            }
            else
            {
                return Explanation.NoMatch("No matching clause", subsOnNoMatch);
            }
        }

        private readonly LogOddsFusionQuery pclass;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new LogOddsFusionWeight(searcher, scoreMode, boost, this);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (clauses.IsEmpty())
        {
            return new MatchNoDocsQuery("empty LogOddsFusionQuery");
        }

        if (clauses.Count() == 1)
        {
            return orderedClauses[0];
        }

        bool actuallyRewritten = false;
        IList<Query> rewrittenClauses = new List<Query>();
        IList<float> newWeights = signalWeights != null ? new List<float>() : null;
        IList<float> newLogitMin = logitMin != null ? new List<float>() : null;
        IList<float> newLogitMax = logitMax != null ? new List<float>() : null;
        for (int i = 0; i < orderedClauses.Count; i++)
        {
            Query sub = orderedClauses[i];
            Query rewrittenSub = sub.Rewrite(indexSearcher);
            if (rewrittenSub != sub || sub.GetType() == typeof(MatchNoDocsQuery))
            {
                actuallyRewritten = true;
            }

            if (rewrittenSub.GetType() != typeof(MatchNoDocsQuery))
            {
                rewrittenClauses.Add(rewrittenSub);
                if (newWeights != null)
                {
                    newWeights.Add(signalWeights[i]);
                }

                if (newLogitMin != null)
                {
                    newLogitMin.Add(logitMin[i]);
                    newLogitMax.Add(logitMax[i]);
                }
            }
        }

        if (actuallyRewritten == false)
        {
            return base.Rewrite(indexSearcher);
        }

        if (rewrittenClauses.IsEmpty())
        {
            return new MatchNoDocsQuery("empty LogOddsFusionQuery");
        }

        if (rewrittenClauses.Count == 1)
        {
            return rewrittenClauses[0];
        }

        float[] filteredWeights = ToFloatArray(newWeights);
        if (filteredWeights != null)
        {
            float sum = 0;
            foreach (float w in filteredWeights)
            {
                sum += w;
            }

            if (sum > 0)
            {
                for (int i = 0; i < filteredWeights.Length; i++)
                {
                    filteredWeights[i] /= sum;
                }
            }
        }

        return new LogOddsFusionQuery(rewrittenClauses, alpha, filteredWeights, ToFloatArray(newLogitMin), ToFloatArray(newLogitMax));
    }

    public override void Visit(QueryVisitor visitor)
    {
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
        foreach (Query q in clauses)
        {
            q.Visit(v);
        }
    }

    public override string ToString(string field)
    {
        string @base = this.orderedClauses.Stream().Map((subquery) =>
        {
            if (subquery is BooleanQuery)
            {
                return "(" + subquery.ToString(field) + ")";
            }

            return subquery.ToString(field);
        }).Collect(Collectors.Joining(" & ", "LogOdds(", ")^" + JavaText.Format(alpha)));
        if (signalWeights != null)
        {
            return @base + " w=" + Arrays.ToString(signalWeights);
        }

        return @base;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((LogOddsFusionQuery)other);
    }

    private bool EqualsTo(LogOddsFusionQuery other)
    {
        return alpha == other.alpha && Objects.Equals(clauses, other.clauses) && Arrays.Equals(signalWeights, other.signalWeights) && Arrays.Equals(logitMin, other.logitMin) && Arrays.Equals(logitMax, other.logitMax);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + FloatUtils.FloatToIntBits(alpha);
        h = 31 * h + Objects.GetHashCode(clauses);
        h = 31 * h + Arrays.GetHashCode(signalWeights);
        h = 31 * h + Arrays.GetHashCode(logitMin);
        h = 31 * h + Arrays.GetHashCode(logitMax);
        return h;
    }

    private static float[] ToFloatArray(IList<float> list)
    {
        if (list == null)
        {
            return null;
        }

        float[] result = new float[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            result[i] = list[i];
        }

        return result;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
