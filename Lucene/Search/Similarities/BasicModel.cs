namespace Lucene.Search.Similarities;

/// <summary>
/// This class acts as the base class for the specific <i>basic model</i> implementations in the
/// DFR framework. Basic models compute the <i>informative content Inf_1 =
/// -log_2Prob_1 </i>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="DFRSimilarity"/>
public abstract class BasicModel
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public BasicModel()
    {
    }

    /// <summary>
    /// Returns the informative content score combined with the after effect, more specifically <c>informationContentScore * aeTimes1pTfn / (1 + tfn)</c>. This function must be non-decreasing with
    /// <c>tfn</c>.
    /// </summary>
    public abstract double Score(BasicStats stats, double tfn, double aeTimes1pTfn);
    /// <summary>
    /// Returns an explanation for the score. Subclasses must override this method.
    /// </summary>
    public abstract Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn);
    /// <summary>
    /// Subclasses must override this method to return the code of the basic model formula. Refer to
    /// the original paper for the list.
    /// </summary>
    public abstract override string ToString();
}
