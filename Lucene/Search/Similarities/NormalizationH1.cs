namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Normalization model that assumes a uniform distribution of the term frequency.
/// </para>
/// <para>
/// While this model is parameterless in the <see href="http://citeseer.ist.psu.edu/viewdoc/summary?doi=10.1.1.101.742">original article</see>, <see href="http://dl.acm.org/citation.cfm?id=1835490">information-based models</see> (see <see cref="IBSimilarity"/>) introduced a multiplying factor. The default value for the <c>c</c> parameter is
/// <c>1</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NormalizationH1 : Normalization
{
    private readonly float c;
    /// <summary>
    /// Creates NormalizationH1 with the supplied parameter <c>c</c>.
    /// </summary>
    /// <param name="c">hyper-parameter that controls the term frequency normalization with respect to the
    ///     document length.</param>
    public NormalizationH1(float c)
    {
        // unbounded but typical range 0..10 or so
        if (float.IsFinite(c) == false || c < 0)
        {
            throw new ArgumentException("illegal c value: " + c + ", must be a non-negative finite value");
        }

        this.c = c;
    }

    /// <summary>
    /// Calls <see cref="NormalizationH1">NormalizationH1(1)</see>
    /// </summary>
    public NormalizationH1() : this(1)
    {
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return tf * c * (stats.GetAvgFieldLength() / len);
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)Tfn(stats, tf, len), GetType().GetSimpleName() + ", computed as tf * c * (avgfl / fl) from:", Explanation.Match((float)tf, "tf, number of occurrences of term in the document"), Explanation.Match(c, "c, hyper-parameter"), Explanation.Match((float)stats.GetAvgFieldLength(), "avgfl, average length of field across all documents"), Explanation.Match((float)len, "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "1";
    }

    /// <summary>
    /// Returns the <c>c</c> parameter.
    /// </summary>
    /// <seealso cref="NormalizationH1"/>
    public virtual float GetC()
    {
        return c;
    }
}
