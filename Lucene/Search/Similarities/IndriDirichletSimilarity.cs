namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Bayesian smoothing using Dirichlet priors as implemented in the Indri Search engine
/// (http://www.lemurproject.org/indri.php). Indri Dirichelet Smoothing!
/// </para>
/// <code>
/// tf_E + mu*P(t|D) P(t|E)= documentLength + documentMu
/// mu*P(t|C) + tf_D where P(t|D)= doclen + mu
/// </code>
/// <para>
/// A larger value for mu, produces more smoothing. Smoothing is most important for short
/// documents where the probabilities are more granular.
/// </para>
/// </summary>
public class IndriDirichletSimilarity : LMSimilarity
{
    /// <summary>
    /// The μ parameter.
    /// </summary>
    private readonly float mu;
    /// <summary>
    /// Instantiates the similarity with the provided parameters.
    /// </summary>
    public IndriDirichletSimilarity(ICollectionModel collectionModel, bool discountOverlaps, float mu) : base(collectionModel, discountOverlaps)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the provided μ parameter.
    /// </summary>
    public IndriDirichletSimilarity(ICollectionModel collectionModel, float mu) : base(collectionModel)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the provided μ parameter.
    /// </summary>
    public IndriDirichletSimilarity(float mu)
    {
        this.mu = mu;
    }

    /// <summary>
    /// Instantiates the similarity with the default μ value of 2000.
    /// </summary>
    public IndriDirichletSimilarity(ICollectionModel collectionModel) : this(collectionModel, 2000)
    {
    }

    /// <summary>
    /// Instantiates the similarity with the default μ value of 2000.
    /// </summary>
    public IndriDirichletSimilarity() : this(new IndriCollectionModel(), 2000)
    {
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        double collectionProbability = ((LMStats)stats).GetCollectionProbability();
        double score = (freq + (mu * collectionProbability)) / (docLen + mu);
        return Math.Log(score);
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0F)
        {
            subs.Add(Explanation.Match(stats.GetBoost(), "boost"));
        }

        subs.Add(Explanation.Match(mu, "mu"));
        double collectionProbability = ((LMStats)stats).GetCollectionProbability();
        Explanation weightExpl = Explanation.Match((float)Math.Log((freq + (mu * collectionProbability)) / (docLen + mu)), "term weight");
        subs.Add(weightExpl);
        subs.Add(Explanation.Match((float)Math.Log(mu / (docLen + mu)), "document norm"));
        base.Explain(subs, stats, freq, docLen);
    }

    /// <summary>
    /// Returns the μ parameter.
    /// </summary>
    public virtual float GetMu()
    {
        return mu;
    }

    public override string GetName()
    {
        return String.Format(Locale.Root, "IndriDirichlet({0:F6})", GetMu());
    }

    /// <summary>
    /// Models <c>p(w|C)</c> as the number of occurrences of the term in the collection, divided by
    /// the total number of tokens <c>+ 1</c>.
    /// </summary>
    public class IndriCollectionModel : ICollectionModel
    {
        /// <summary>
        /// Sole constructor: parameter-free
        /// </summary>
        public IndriCollectionModel()
        {
        }

        public virtual double ComputeProbability(BasicStats stats)
        {
            return ((double)stats.GetTotalTermFreq()) / ((double)stats.GetNumberOfFieldTokens());
        }

        public virtual string GetName()
        {
            return null;
        }
    }
}
