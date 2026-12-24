namespace Lucene.Search.Similarities;

/// <summary>
/// This class acts as the base class for the implementations of the term frequency normalization
/// methods in the DFR framework.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="DFRSimilarity"/>
public abstract class Normalization
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Normalization()
    {
    }

    /// <summary>
    /// Returns the normalized term frequency.
    /// </summary>
    /// <param name = "len">the field length.</param>
    public abstract double Tfn(BasicStats stats, double tf, double len);
    /// <summary>
    /// <para>
    /// Returns an explanation for the normalized term frequency.
    /// </para>
    /// <para>
    /// The default normalization methods use the field length of the document and the average field
    /// length to compute the normalized term frequency. This method provides a generic explanation for
    /// such methods. Subclasses that use other statistics must override this method.
    /// </para>
    /// </summary>
    public virtual Explanation Explain(BasicStats stats, double tf, double len)
    {
        return Explanation.Match((float)Tfn(stats, tf, len), GetType().GetSimpleName() + ", computed from:", Explanation.Match((float)tf, "tf, number of occurrences of term in the document"), Explanation.Match((float)stats.GetAvgFieldLength(), "avgfl, average length of field across all documents"), Explanation.Match((float)len, "fl, field length of the document"));
    }

    /// <summary>
    /// Implementation used when there is no normalization.
    /// </summary>
    public sealed class NoNormalization : Normalization
    {
        /// <summary>
        /// Sole constructor: parameter-free
        /// </summary>
        public NoNormalization()
        {
        }

        public override double Tfn(BasicStats stats, double tf, double len)
        {
            return tf;
        }

        public override Explanation Explain(BasicStats stats, double tf, double len)
        {
            return Explanation.Match(1, "no normalization");
        }

        public override string ToString()
        {
            return "";
        }
    }

    /// <summary>
    /// Subclasses must override this method to return the code of the normalization formula. Refer to
    /// the original paper for the list.
    /// </summary>
    public abstract override string ToString();
}
