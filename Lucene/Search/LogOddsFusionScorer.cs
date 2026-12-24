namespace Lucene.Search;

/// <summary>
/// <para>
/// Scorer for <see cref="LogOddsFusionQuery"/>. Combines sub-scorer outputs (assumed to be probabilities
/// in (0, 1)) via log-odds fusion with multiplicative confidence scaling.
/// </para>
/// <para>
/// The scoring formula is:
/// </para>
/// <code>
///   gatedLogit  = softplus(logit(clamp(subScore)))   for each matching sub-scorer
///   logitSum    = sum of gatedLogit values
///   meanLogit   = logitSum / n   (n = total clause count, not just matching)
///   scaledLogit = meanLogit * pow(n, alpha)
///   score       = sigmoid(scaledLogit)
/// </code>
/// <para>
/// Softplus gating (<c>log(1 + exp(x))</c>) is applied to logit values before aggregation. This
/// distinguishes "absence of evidence" (non-matching sub-scorer, contributes 0) from "evidence of
/// absence" (matching sub-scorer with weak probability, contributes a small positive value). A
/// matching sub-scorer always contributes more than a non-matching one, preserving the ordering
/// among weak matches while ensuring that no match is ever penalized.
/// </para>
/// <para>
/// Non-matching sub-scorers contribute logit(0.5) = 0 (neutral evidence).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class LogOddsFusionScorer : DisjunctionScorer
{
    private static readonly float CLAMP_MIN = 1E-7F;
    private static readonly float CLAMP_MAX = 1F - 1E-7F;
    private readonly IList<Scorer> subScorers;
    private readonly int totalClauses;
    private readonly float scalingFactor;
    private readonly float[] signalWeights;
    private readonly float[] logitMin;
    private readonly float[] logitMax;
    private readonly IdentityHashMap<Scorer, int> scorerIndexMap;
    private readonly DisjunctionScoreBlockBoundaryPropagator disjunctionBlockPropagator;
    /// <summary>
    /// Creates a new LogOddsFusionScorer.
    /// </summary>
    /// <param name = "subScorers">the sub scorers to combine</param>
    /// <param name = "totalClauses">the total number of clauses (including non-matching)</param>
    /// <param name = "alpha">confidence scaling exponent (0.5 = sqrt(n) law)</param>
    /// <param name = "signalWeights">per-signal weights parallel to subScorers (null for uniform weighting).
    ///     When provided, the scoring formula uses weighted sum instead of mean. Weights must be
    ///     non-negative and should sum to 1.</param>
    /// <param name = "logitMin">per-signal logit lower bounds for normalization (null to use softplus gating).
    ///     When provided together with logitMax, logit values are normalized to [0, 1] instead of
    ///     applying softplus. This ensures non-negative contributions while preserving learned signal
    ///     scale calibration.</param>
    /// <param name = "logitMax">per-signal logit upper bounds for normalization (null to use softplus gating)</param>
    /// <param name = "scoreMode">the score mode</param>
    /// <param name = "leadCost">the lead cost for iteration</param>
    internal LogOddsFusionScorer(IList<Scorer> subScorers, int totalClauses, float alpha, float[] signalWeights, float[] logitMin, float[] logitMax, ScoreMode scoreMode, long leadCost) : base(subScorers, scoreMode, leadCost)
    {
        this.subScorers = subScorers;
        this.totalClauses = totalClauses;
        this.scalingFactor = (float)Math.Pow(totalClauses, alpha);
        this.signalWeights = signalWeights;
        this.logitMin = logitMin;
        this.logitMax = logitMax;
        if (signalWeights != null)
        {
            this.scorerIndexMap = new IdentityHashMap<Scorer, int>(subScorers.Count);
            for (int i = 0; i < subScorers.Count; i++)
            {
                this.scorerIndexMap.Put(subScorers[i], i);
            }
        }
        else
        {
            this.scorerIndexMap = null;
        }

        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            this.disjunctionBlockPropagator = new DisjunctionScoreBlockBoundaryPropagator(subScorers);
        }
        else
        {
            this.disjunctionBlockPropagator = null;
        }
    }

    internal static float ClampProbability(float p)
    {
        return Math.Clamp(p, CLAMP_MIN, CLAMP_MAX);
    }

    internal static float Logit(float p)
    {
        float clamped = ClampProbability(p);
        return (float)Math.Log(clamped / (1F - clamped));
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

    /// <summary>
    /// <para>
    /// Softplus function: log(1 + exp(x)). Always positive, smooth approximation of ReLU. For large
    /// positive x, approaches x. For large negative x, approaches 0 from above. At x=0, returns log(2)
    /// ~ 0.693.
    /// </para>
    /// <para>
    /// Uses a numerically stable formulation: for x &gt; 20, softplus(x) ~ x.
    /// </para>
    /// </summary>
    internal static float Softplus(float x)
    {
        if (x > 20F)
        {
            return x;
        }

        return (float)MathUtils.Log1p(Math.Exp(x));
    }

    /// <summary>
    /// Applies gating to a logit value: normalization if bounds are set, softplus otherwise.
    /// </summary>
    private float GateLogit(float rawLogit, int signalIndex)
    {
        if (logitMin != null)
        {
            float range = logitMax[signalIndex] - logitMin[signalIndex];
            if (range > 0)
            {
                return Math.Clamp((rawLogit - logitMin[signalIndex]) / range, 0F, 1F);
            }

            return 0.5F;
        }

        return Softplus(rawLogit);
    }

    protected override float Score(DisiWrapper topList)
    {
        double logitSum = 0;
        for (DisiWrapper w = topList; w != null; w = w.next)
        {
            float subScore = w.scorable.Score();
            int idx = scorerIndexMap != null ? scorerIndexMap[w.scorer] : -1;
            float gated = GateLogit(Logit(subScore), idx >= 0 ? idx : 0);
            if (scorerIndexMap != null)
            {
                logitSum += signalWeights[idx] * gated;
            }
            else
            {
                logitSum += gated;
            }
        }

        // Non-matching sub-scorers contribute 0.
        // With weights: sum(w_i * gated_i) already accounts for the 1/n factor.
        // Without weights: divide by totalClauses to compute the mean.
        float scaledLogit = 0F;
        if (signalWeights != null)
        {
            scaledLogit = (float)logitSum * scalingFactor;
        }
        else
        {
            scaledLogit = (float)(logitSum / totalClauses) * scalingFactor;
        }

        return Sigmoid(scaledLogit);
    }

    public override int AdvanceShallow(int target)
    {
        if (disjunctionBlockPropagator != null)
        {
            return disjunctionBlockPropagator.AdvanceShallow(target);
        }

        return base.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        // Safe upper bound: gateLogit is monotone in p (both softplus and normalize are monotone),
        // weights are non-negative, sum of upper bounds >= sum of actuals, and sigmoid is monotone.
        double maxLogitSum = 0;
        for (int i = 0; i < subScorers.Count; i++)
        {
            Scorer scorer = subScorers[i];
            if (scorer.DocID() <= upTo)
            {
                float maxSubScore = scorer.GetMaxScore(upTo);
                float gated = GateLogit(Logit(maxSubScore), i);
                if (signalWeights != null)
                {
                    maxLogitSum += signalWeights[i] * gated;
                }
                else
                {
                    maxLogitSum += gated;
                }
            }
        }

        float scaledLogit = 0F;
        if (signalWeights != null)
        {
            scaledLogit = (float)maxLogitSum * scalingFactor;
        }
        else
        {
            scaledLogit = (float)(maxLogitSum / totalClauses) * scalingFactor;
        }

        return Sigmoid(scaledLogit);
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        if (disjunctionBlockPropagator != null)
        {
            disjunctionBlockPropagator.SetMinCompetitiveScore(minScore);
        }
    }
}
