namespace Lucene.Search.Similarities;

/// <summary>
/// The probabilistic distribution used to model term occurrence in information-based models.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IBSimilarity"/>
public abstract class Distribution
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Distribution()
    {
    }

    /// <summary>
    /// Computes the score.
    /// </summary>
    public abstract double Score(BasicStats stats, double tfn, double lambda);
    /// <summary>
    /// Explains the score. Returns the name of the model only, since both <c>tfn</c> and <c>lambda</c> are explained elsewhere.
    /// </summary>
    public virtual Explanation Explain(BasicStats stats, double tfn, double lambda)
    {
        return Explanation.Match((float)Score(stats, tfn, lambda), GetType().GetSimpleName());
    }

    /// <summary>
    /// Subclasses must override this method to return the name of the distribution.
    /// </summary>
    public abstract override string ToString();
}
