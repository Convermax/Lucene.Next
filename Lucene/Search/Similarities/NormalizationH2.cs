using static Lucene.Search.Similarities.SimilarityBase;

namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Normalization model in which the term frequency is inversely related to the length.
/// </para>
/// <para>
/// While this model is parameterless in the <see href="http://citeseer.ist.psu.edu/viewdoc/summary?doi=10.1.1.101.742">original article</see>, the
/// <see href="http://theses.gla.ac.uk/1570/">thesis</see> introduces the parameterized variant. The
/// default value for the <c>c</c> parameter is <c>1</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NormalizationH2 : Normalization
{
    private readonly float c;
    /// <summary>
    /// Creates NormalizationH2 with the supplied parameter <c>c</c>.
    /// </summary>
    /// <param name="c">hyper-parameter that controls the term frequency normalization with respect to the
    ///     document length.</param>
    public NormalizationH2(float c)
    {
        // unbounded but typical range 0..10 or so
        if (float.IsFinite(c) == false || c < 0)
        {
            throw new ArgumentException("illegal c value: " + c + ", must be a non-negative finite value");
        }

        this.c = c;
    }

    /// <summary>
    /// Calls <see cref="NormalizationH2">NormalizationH2(1)</see>
    /// </summary>
    public NormalizationH2() : this(1)
    {
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return tf * Log2(1 + c * stats.GetAvgFieldLength() / len);
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)Tfn(stats, tf, len), GetType().GetSimpleName() + ", computed as tf * log2(1 + c * avgfl / fl) from:", Explanation.Match((float)tf, "tf, number of occurrences of term in the document"), Explanation.Match(c, "c, hyper-parameter"), Explanation.Match((float)stats.GetAvgFieldLength(), "avgfl, average length of field across all documents"), Explanation.Match((float)len, "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "2";
    }

    /// <summary>
    /// Returns the <c>c</c> parameter.
    /// </summary>
    /// <seealso cref="NormalizationH2"/>
    public virtual float GetC()
    {
        return c;
    }
}
