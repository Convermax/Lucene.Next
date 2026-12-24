namespace Lucene.Search.Similarities;

/// <summary>
/// Dirichlet Priors normalization
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NormalizationH3 : Normalization
{
    private readonly float mu;
    /// <summary>
    /// Calls <see cref="NormalizationH3">NormalizationH3(800)</see>
    /// </summary>
    public NormalizationH3() : this(800F)
    {
    }

    /// <summary>
    /// Creates NormalizationH3 with the supplied parameter <c>μ</c>.
    /// </summary>
    /// <param name="mu">smoothing parameter <c>μ</c></param>
    public NormalizationH3(float mu)
    {
        if (float.IsFinite(mu) == false || mu < 0)
        {
            throw new ArgumentException("illegal mu value: " + mu + ", must be a non-negative finite value");
        }

        this.mu = mu;
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return (tf + mu * ((stats.GetTotalTermFreq() + 1F) / (stats.GetNumberOfFieldTokens() + 1F))) / (len + mu) * mu;
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)Tfn(stats, tf, len), GetType().GetSimpleName() + ", computed as (tf + mu * ((F+1) / (T+1))) / (fl + mu) * mu from:", Explanation.Match((float)tf, "tf, number of occurrences of term in the document"), Explanation.Match(mu, "mu, smoothing parameter"), Explanation.Match((float)stats.GetTotalTermFreq(), "F,  total number of occurrences of term across all documents"), Explanation.Match((float)stats.GetNumberOfFieldTokens(), "T, total number of tokens of the field across all documents"), Explanation.Match((float)len, "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "3(" + JavaText.Format(mu) + ")";
    }

    /// <summary>
    /// Returns the parameter <c>μ</c>
    /// </summary>
    /// <seealso cref="NormalizationH3"/>
    public virtual float GetMu()
    {
        return mu;
    }
}
