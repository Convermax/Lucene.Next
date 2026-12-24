namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Computes the measure of divergence from independence for DFI scoring functions.
/// </para>
/// <para>
/// See http://trec.nist.gov/pubs/trec21/papers/irra.web.nb.pdf for more information on different
/// methods.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Independence
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Independence()
    {
    }

    /// <summary>
    /// Computes distance from independence
    /// </summary>
    /// <param name = "freq">actual term frequency</param>
    /// <param name = "expected">expected term frequency</param>
    public abstract double Score(double freq, double expected);
    // subclasses must provide a name
    public abstract override string ToString();
}
