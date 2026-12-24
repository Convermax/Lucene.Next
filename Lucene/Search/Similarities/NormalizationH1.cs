using J2N;

namespace Lucene.Search.Similarities;

public class NormalizationH1 : Normalization
{
    private readonly float c;
    /// <summary>
    /// Creates NormalizationH1 with the supplied parameter <code>c</code>.
    /// </summary>
    /// <param name = "c">hyper-parameter that controls the term frequency normalization with respect to the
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
    /// Calls {@link #NormalizationH1(float) NormalizationH1(1)}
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
        return Explanation.Match((float)(Tfn(stats, tf, len)), GetType().GetSimpleName() + ", computed as tf * c * (avgfl / fl) from:", Explanation.Match((float)(tf), "tf, number of occurrences of term in the document"), Explanation.Match(c, "c, hyper-parameter"), Explanation.Match((float)(stats.GetAvgFieldLength()), "avgfl, average length of field across all documents"), Explanation.Match((float)(len), "fl, field length of the document"));
    }

    public override string ToString()
    {
        return "1";
    }

    /// <summary>
    /// Returns the <code>c</code> parameter.
    /// </summary>
    /// <remarks>@see#NormalizationH1(float)</remarks>
    public virtual float GetC()
    {
        return c;
    }
}
