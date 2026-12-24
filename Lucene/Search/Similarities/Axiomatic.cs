namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Axiomatic approaches for IR. From Hui Fang and Chengxiang Zhai 2005. An Exploration of Axiomatic
/// Approaches to Information Retrieval. In Proceedings of the 28th annual international ACM SIGIR
/// conference on Research and development in information retrieval (SIGIR '05). ACM, New York, NY,
/// USA, 480-487.
/// </para>
/// <para>
/// There are a family of models. All of them are based on BM25, Pivoted Document Length
/// Normalization and Language model with Dirichlet prior. Some components (e.g. Term Frequency,
/// Inverted Document Frequency) in the original models are modified so that they follow some
/// axiomatic constraints.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Axiomatic : SimilarityBase
{
    /// <summary>
    /// hyperparam for the growth function
    /// </summary>
    protected readonly float s;
    /// <summary>
    /// hyperparam for the primitive weighthing function
    /// </summary>
    protected readonly float k;
    /// <summary>
    /// the query length
    /// </summary>
    protected readonly int queryLen;
    /// <summary>
    /// Constructor setting all Axiomatic hyperparameters and using default discountOverlaps value.
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "queryLen">the query length</param>
    /// <param name = "k">hyperparam for the primitive weighting function</param>
    public Axiomatic(float s, int queryLen, float k) : this(true, s, queryLen, k)
    {
    }

    /// <summary>
    /// Constructor setting all Axiomatic hyperparameters
    /// </summary>
    /// <param name = "discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "queryLen">the query length</param>
    /// <param name = "k">hyperparam for the primitive weighting function</param>
    public Axiomatic(bool discountOverlaps, float s, int queryLen, float k) : base(discountOverlaps)
    {
        if (float.IsFinite(s) == false || float.IsNaN(s) || s < 0 || s > 1)
        {
            throw new ArgumentException("illegal s value: " + s + ", must be between 0 and 1");
        }

        if (float.IsFinite(k) == false || float.IsNaN(k) || k < 0 || k > 1)
        {
            throw new ArgumentException("illegal k value: " + k + ", must be between 0 and 1");
        }

        if (queryLen < 0)
        {
            throw new ArgumentException("illegal query length value: " + queryLen + ", must be larger 0");
        }

        this.s = s;
        this.queryLen = queryLen;
        this.k = k;
    }

    /// <summary>
    /// Constructor setting only s, letting k and queryLen to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    public Axiomatic(float s) : this(s, 1, 0.35F)
    {
    }

    /// <summary>
    /// Constructor setting s and queryLen, letting k to default
    /// </summary>
    /// <param name = "s">hyperparam for the growth function</param>
    /// <param name = "queryLen">the query length</param>
    public Axiomatic(float s, int queryLen) : this(s, queryLen, 0.35F)
    {
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public Axiomatic() : this(0.25F, 1, 0.35F)
    {
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        double score = Tf(stats, freq, docLen) * Ln(stats, freq, docLen) * Tfln(stats, freq, docLen) * Idf(stats, freq, docLen) - Gamma(stats, freq, docLen);
        score *= stats.boost;
        // AxiomaticF3 similarities might produce negative scores due to their gamma component
        return Math.Max(0, score);
    }

    protected internal override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List<Explanation>();
        double f = freq.GetValue().DoubleValue();
        Explain(subs, stats, f, docLen);
        double score = Tf(stats, f, docLen) * Ln(stats, f, docLen) * Tfln(stats, f, docLen) * Idf(stats, f, docLen) - Gamma(stats, f, docLen);
        Explanation explanation = Explanation.Match((float)score, "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed from:", subs);
        if (stats.boost != 1F)
        {
            explanation = Explanation.Match((float)(score * stats.boost), "Boosted score, computed as (score * boost) from:", explanation, Explanation.Match((float)stats.boost, "Query boost"));
        }

        if (score < 0)
        {
            explanation = Explanation.Match(0, "max of:", Explanation.Match(0, "Minimum legal score"), explanation);
        }

        return explanation;
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0D)
        {
            subs.Add(Explanation.Match((float)stats.GetBoost(), "boost, query boost"));
        }

        subs.Add(Explanation.Match(this.k, "k, hyperparam for the primitive weighting function"));
        subs.Add(Explanation.Match(this.s, "s, hyperparam for the growth function"));
        subs.Add(Explanation.Match(this.queryLen, "queryLen, query length"));
        subs.Add(TfExplain(stats, freq, docLen));
        subs.Add(LnExplain(stats, freq, docLen));
        subs.Add(TflnExplain(stats, freq, docLen));
        subs.Add(IdfExplain(stats, freq, docLen));
        subs.Add(Explanation.Match((float)Gamma(stats, freq, docLen), "gamma"));
        base.Explain(subs, stats, freq, docLen);
    }

    /// <summary>
    /// Name of the axiomatic method.
    /// </summary>
    public abstract override string ToString();
    /// <summary>
    /// compute the term frequency component
    /// </summary>
    protected abstract double Tf(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// compute the document length component
    /// </summary>
    protected abstract double Ln(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// compute the mixed term frequency and document length component
    /// </summary>
    protected abstract double Tfln(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// compute the inverted document frequency component
    /// </summary>
    protected abstract double Idf(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// compute the gamma component (only for F3EXp and F3LOG)
    /// </summary>
    protected abstract double Gamma(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// Explain the score of the term frequency component for a single document
    /// </summary>
    /// <param name = "stats">the corpus level statistics</param>
    /// <param name = "freq">number of occurrences of term in the document</param>
    /// <param name = "docLen">the document length</param>
    /// <returns>Explanation of how the tf component was computed</returns>
    protected abstract Explanation TfExplain(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// Explain the score of the document length component for a single document
    /// </summary>
    /// <param name = "stats">the corpus level statistics</param>
    /// <param name = "freq">number of occurrences of term in the document</param>
    /// <param name = "docLen">the document length</param>
    /// <returns>Explanation of how the ln component was computed</returns>
    protected abstract Explanation LnExplain(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// Explain the score of the mixed term frequency and document length component for a single
    /// document
    /// </summary>
    /// <param name = "stats">the corpus level statistics</param>
    /// <param name = "freq">number of occurrences of term in the document</param>
    /// <param name = "docLen">the document length</param>
    /// <returns>Explanation of how the tfln component was computed</returns>
    protected abstract Explanation TflnExplain(BasicStats stats, double freq, double docLen);
    /// <summary>
    /// Explain the score of the inverted document frequency component for a single document
    /// </summary>
    /// <param name = "stats">the corpus level statistics</param>
    /// <param name = "freq">number of occurrences of term in the document</param>
    /// <param name = "docLen">the document length</param>
    /// <returns>Explanation of how the idf component was computed</returns>
    protected abstract Explanation IdfExplain(BasicStats stats, double freq, double docLen);
}
