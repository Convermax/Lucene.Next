namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Implements the <i>divergence from randomness (DFR)</i> framework introduced in Gianni Amati and
/// Cornelis Joost Van Rijsbergen. 2002. Probabilistic models of information retrieval based on
/// measuring the divergence from randomness. ACM Trans. Inf. Syst. 20, 4 (October 2002), 357-389.
/// </para>
/// <para>
/// The DFR scoring formula is composed of three separate components: the <i>basic model</i>,
/// the <i>aftereffect</i> and an additional <i>normalization</i> component, represented by the
/// classes <c>BasicModel</c>, <c>AfterEffect</c> and <c>Normalization</c>, respectively. The
/// names of these classes were chosen to match the names of their counterparts in the Terrier IR
/// engine.
/// </para>
/// <para>
/// To construct a DFRSimilarity, you must specify the implementations for all three components of
/// DFR:
/// </para>
/// <list type="number">
/// <item><description><see cref="BasicModel"/>: Basic model of information content:
///       <list type="bullet">
/// <item><description><see cref="BasicModelG"/>: Geometric approximation of Bose-Einstein</description></item>
/// <item><description><see cref="BasicModelIn"/>: Inverse document frequency</description></item>
/// <item><description><see cref="BasicModelIne"/>: Inverse expected document frequency [mixture of Poisson and
///             IDF]</description></item>
/// <item><description><see cref="BasicModelIF"/>: Inverse term frequency [approximation of I(ne)]</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description><see cref="AfterEffect"/>: First normalization of information gain:
///
/// <list type="bullet">
/// <item><description><see cref="AfterEffectL"/>: Laplace's law of succession</description></item>
/// <item><description><see cref="AfterEffectB"/>: Ratio of two Bernoulli processes</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description><see cref="Normalization"/>: Second (length) normalization:
///
/// <list type="bullet">
/// <item><description><see cref="NormalizationH1"/>: Uniform distribution of term frequency</description></item>
/// <item><description><see cref="NormalizationH2"/>: term frequency density inversely related to length</description></item>
/// <item><description><see cref="NormalizationH3"/>: term frequency normalization provided by Dirichlet prior</description></item>
/// <item><description><see cref="NormalizationZ"/>: term frequency normalization provided by a Zipfian relation</description></item>
/// <item><description><see cref="Lucene.Search.Similarities.Normalization.NoNormalization"/>: no second normalization</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// <para>
/// Note that <i>qtf</i>, the multiplicity of term-occurrence in the query, is not handled by
/// this implementation.
/// </para>
/// <para>
/// Note that basic models BE (Limiting form of Bose-Einstein), P (Poisson approximation of the
/// Binomial) and D (Divergence approximation of the Binomial) are not implemented because their
/// formula couldn't be written in a way that makes scores non-decreasing with the normalized term
/// frequency.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="BasicModel"/>
/// <seealso cref="AfterEffect"/>
/// <seealso cref="Normalization"/>
public class DFRSimilarity : SimilarityBase
{
    /// <summary>
    /// The basic model for information content.
    /// </summary>
    protected readonly BasicModel basicModel;
    /// <summary>
    /// The first normalization of the information content.
    /// </summary>
    protected readonly AfterEffect afterEffect;
    /// <summary>
    /// The term frequency normalization.
    /// </summary>
    protected readonly Normalization normalization;
    /// <summary>
    /// <para>
    /// Creates DFRSimilarity from the three components and using default discountOverlaps value.
    /// </para>
    /// <para>
    /// Note that <c>null</c> values are not allowed: if you want no normalization, instead
    /// pass <see cref="Lucene.Search.Similarities.Normalization.NoNormalization"/>.
    /// </para>
    /// </summary>
    /// <param name="basicModel">Basic model of information content</param>
    /// <param name="afterEffect">First normalization of information gain</param>
    /// <param name="normalization">Second (length) normalization</param>
    public DFRSimilarity(BasicModel basicModel, AfterEffect afterEffect, Normalization normalization) : this(basicModel, afterEffect, normalization, true)
    {
    }

    /// <summary>
    /// <para>
    /// Creates DFRSimilarity from the three components and with the specified discountOverlaps value.
    /// </para>
    /// <para>
    /// Note that <c>null</c> values are not allowed: if you want no normalization, instead
    /// pass <see cref="Lucene.Search.Similarities.Normalization.NoNormalization"/>.
    /// </para>
    /// </summary>
    /// <param name="basicModel">Basic model of information content</param>
    /// <param name="afterEffect">First normalization of information gain</param>
    /// <param name="normalization">Second (length) normalization</param>
    /// <param name="discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    public DFRSimilarity(BasicModel basicModel, AfterEffect afterEffect, Normalization normalization, bool discountOverlaps) : base(discountOverlaps)
    {
        if (basicModel == null || afterEffect == null || normalization == null)
        {
            throw new NullReferenceException("null parameters not allowed.");
        }

        this.basicModel = basicModel;
        this.afterEffect = afterEffect;
        this.normalization = normalization;
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        double tfn = normalization.Tfn(stats, freq, docLen);
        double aeTimes1pTfn = afterEffect.ScoreTimes1pTfn(stats);
        return stats.GetBoost() * basicModel.Score(stats, tfn, aeTimes1pTfn);
    }

    protected override void Explain(IList<Explanation> subs, BasicStats stats, double freq, double docLen)
    {
        if (stats.GetBoost() != 1.0D)
        {
            subs.Add(Explanation.Match((float)stats.GetBoost(), "boost, query boost"));
        }

        Explanation normExpl = normalization.Explain(stats, freq, docLen);
        double tfn = normalization.Tfn(stats, freq, docLen);
        double aeTimes1pTfn = afterEffect.ScoreTimes1pTfn(stats);
        subs.Add(normExpl);
        subs.Add(basicModel.Explain(stats, tfn, aeTimes1pTfn));
        subs.Add(afterEffect.Explain(stats, tfn));
    }

    protected internal override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List<Explanation>();
        Explain(subs, stats, freq.GetValue().DoubleValue(), docLen);
        return Explanation.Match((float)Score(stats, freq.GetValue().DoubleValue(), docLen), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * " + "basicModel.score(stats, tfn) * afterEffect.score(stats, tfn) from:", subs);
    }

    public override string ToString()
    {
        return "DFR " + basicModel.ToString() + afterEffect.ToString() + normalization.ToString();
    }

    /// <summary>
    /// Returns the basic model of information content
    /// </summary>
    public virtual BasicModel GetBasicModel()
    {
        return basicModel;
    }

    /// <summary>
    /// Returns the first normalization
    /// </summary>
    public virtual AfterEffect GetAfterEffect()
    {
        return afterEffect;
    }

    /// <summary>
    /// Returns the second normalization
    /// </summary>
    public virtual Normalization GetNormalization()
    {
        return normalization;
    }
}
