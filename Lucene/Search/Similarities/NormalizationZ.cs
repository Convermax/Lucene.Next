namespace Lucene.Search.Similarities;

/// <summary>
/// Pareto-Zipf Normalization
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NormalizationZ : Normalization
{
    internal readonly float z;
    /// <summary>
    /// Calls <see cref="NormalizationZ">NormalizationZ(0.3)</see>
    /// </summary>
    public NormalizationZ() : this(0.30F)
    {
    }

    /// <summary>
    /// Creates NormalizationZ with the supplied parameter <c>z</c>.
    /// </summary>
    /// <param name="z">represents <c>A/(A+1)</c> where <c>A</c> measures the specificity of the
    ///     language. It ranges from (0 .. 0.5)</param>
    public NormalizationZ(float z)
    {
        if (float.IsNaN(z) || z <= 0F || z >= 0.5F)
        {
            throw new ArgumentException("illegal z value: " + z + ", must be in the range (0 .. 0.5)");
        }

        this.z = z;
    }

    public override double Tfn(BasicStats stats, double tf, double len)
    {
        return tf * Math.Pow(stats.avgFieldLength / len, z);
    }

    public override Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)Tfn(stats, tf, len), GetType().GetSimpleName() + ", computed as tf * Math.pow(avgfl / fl, z) from:", Explanation.Match((float)tf, "tf, number of occurrences of term in the document"), Explanation.Match((float)stats.GetAvgFieldLength(), "avgfl, average length of field across all documents"), Explanation.Match((float)len, "fl, field length of the document"), Explanation.Match(z, "z, relates to specificity of the language"));
    }

    public override string ToString()
    {
        return "Z(" + JavaText.Format(z) + ")";
    }

    /// <summary>
    /// Returns the parameter <c>z</c>
    /// </summary>
    /// <seealso cref="NormalizationZ"/>
    public virtual float GetZ()
    {
        return z;
    }
}
