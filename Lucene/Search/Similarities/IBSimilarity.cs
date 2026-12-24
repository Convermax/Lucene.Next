namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Provides a framework for the family of information-based models, as described in Stéphane
/// Clinchant and Eric Gaussier. 2010. Information-based models for ad hoc IR. In Proceeding of the
/// 33rd international ACM SIGIR conference on Research and development in information retrieval
/// (SIGIR '10). ACM, New York, NY, USA, 234-241.
/// </para>
/// <para>
/// The retrieval function is of the form <i>RSV(q, d) = ∑ -x^q_w log
/// Prob(X_w ≥ t^d_w | λ_w)</i>, where
/// </para>
/// <list type="bullet">
/// <item><description><i>x^q_w</i> is the query boost;</description></item>
/// <item><description><i>X_w</i> is a random variable that counts the occurrences of word <i>w</i>;</description></item>
/// <item><description><i>t^d_w</i> is the normalized term frequency;</description></item>
/// <item><description><i>λ_w</i> is a parameter.</description></item>
/// </list>
/// <para>
/// The framework described in the paper has many similarities to the DFR framework (see <see cref="DFRSimilarity"/>). It is possible that the two Similarities will be merged at one point.
/// </para>
/// <para>
/// To construct an IBSimilarity, you must specify the implementations for all three components of
/// the Information-Based model.
/// </para>
/// <list type="number">
/// <item><description><see cref="Distribution"/>: Probabilistic distribution used to model term occurrence
///       <list type="bullet">
/// <item><description><see cref="DistributionLL"/>: Log-logistic</description></item>
/// <item><description><see cref="DistributionSPL"/>: Smoothed power-law</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description><see cref="Lambda"/>: λ_w parameter of the probability distribution
///
/// <list type="bullet">
/// <item><description><see cref="LambdaDF"/>: <c>N&lt;sub&gt;w&lt;/sub&gt;/N</c> or average number of documents where w
///             occurs</description></item>
/// <item><description><see cref="LambdaTTF"/>: <c>F&lt;sub&gt;w&lt;/sub&gt;/N</c> or average number of occurrences of w
///             in the collection</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description><see cref="Normalization"/>: Term frequency normalization
///       &lt;blockquote&gt;
///       Any supported DFR normalization (listed in <see cref="DFRSimilarity"/>)
///       &lt;/blockquote&gt;</description></item>
/// </list>
///
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="DFRSimilarity"/>
public class IBSimilarity : SimilarityBase
{
    /// <summary>
    /// The probabilistic distribution used to model term occurrence.
    /// </summary>
    protected readonly Distribution distribution;
    /// <summary>
    /// The <i>lambda (λ_w)</i> parameter.
    /// </summary>
    protected readonly Lambda lambda;
    /// <summary>
    /// The term frequency normalization.
    /// </summary>
    protected readonly Normalization normalization;
    /// <summary>
    /// <para>
    /// Creates IBSimilarity from the three components and using default discountOverlaps value.
    /// </para>
    /// <para>
    /// Note that <c>null</c> values are not allowed: if you want no normalization, instead
    /// pass <see cref="Lucene.Search.Similarities.Normalization.NoNormalization"/>.
    /// </para>
    /// </summary>
    /// <param name="distribution">probabilistic distribution modeling term occurrence</param>
    /// <param name="lambda">distribution's λ_w parameter</param>
    /// <param name="normalization">term frequency normalization</param>
    public IBSimilarity(Distribution distribution, Lambda lambda, Normalization normalization) : this(distribution, lambda, normalization, true)
    {
    }

    /// <summary>
    /// <para>
    /// Creates IBSimilarity from the three components and with the specified discountOverlaps value.
    /// </para>
    /// <para>
    /// Note that <c>null</c> values are not allowed: if you want no normalization, instead
    /// pass <see cref="Lucene.Search.Similarities.Normalization.NoNormalization"/>.
    /// </para>
    /// </summary>
    /// <param name="distribution">probabilistic distribution modeling term occurrence</param>
    /// <param name="lambda">distribution's λ_w parameter</param>
    /// <param name="normalization">term frequency normalization</param>
    /// <param name="discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    public IBSimilarity(Distribution distribution, Lambda lambda, Normalization normalization, bool discountOverlaps) : base(discountOverlaps)
    {
        this.distribution = distribution;
        this.lambda = lambda;
        this.normalization = normalization;
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        return stats.GetBoost() * distribution.Score(stats, normalization.Tfn(stats, freq, docLen), lambda.DoLambda(stats));
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0D)
        {
            subs.Add(Explanation.Match((float)stats.GetBoost(), "boost, query boost"));
        }

        Explanation normExpl = normalization.Explain(stats, freq, docLen);
        Explanation lambdaExpl = lambda.Explain(stats);
        subs.Add(normExpl);
        subs.Add(lambdaExpl);
        subs.Add(distribution.Explain(stats, normExpl.GetValue().FloatValue(), lambdaExpl.GetValue().FloatValue()));
    }

    protected internal override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List<Explanation>();
        Explain(subs, stats, freq.GetValue().DoubleValue(), docLen);
        return Explanation.Match((float)Score(stats, freq.GetValue().DoubleValue(), docLen), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * " + "distribution.score(stats, normalization.tfn(stats, freq," + " docLen), lambda.lambda(stats)) from:", subs);
    }

    /// <summary>
    /// The name of IB methods follow the pattern <c>IB &lt;distribution&gt; &lt;lambda&gt;&lt;normalization&gt;</c>.
    /// The name of the distribution is the same as in the original paper; for the names of lambda
    /// parameters, refer to the javadoc of the <see cref="Lambda"/> classes.
    /// </summary>
    public override string ToString()
    {
        return "IB " + distribution.ToString() + "-" + lambda.ToString() + normalization.ToString();
    }

    /// <summary>
    /// Returns the distribution
    /// </summary>
    public virtual Distribution GetDistribution()
    {
        return distribution;
    }

    /// <summary>
    /// Returns the distribution's lambda parameter
    /// </summary>
    public virtual Lambda GetLambda()
    {
        return lambda;
    }

    /// <summary>
    /// Returns the term frequency normalization
    /// </summary>
    public virtual Normalization GetNormalization()
    {
        return normalization;
    }
}
