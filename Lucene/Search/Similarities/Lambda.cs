namespace Lucene.Search.Similarities;

/// <summary>
/// The <i>lambda (λ_w)</i> parameter in information-based models.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IBSimilarity"/>
public abstract class Lambda
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Lambda()
    {
    }

    /// <summary>
    /// Computes the lambda parameter.
    /// </summary>
    public abstract float DoLambda(BasicStats stats);
    /// <summary>
    /// Explains the lambda parameter.
    /// </summary>
    public abstract Explanation Explain(BasicStats stats);
    /// <summary>
    /// Subclasses must override this method to return the code of the lambda formula. Since the
    /// original paper is not very clear on this matter, and also uses the DFR naming scheme
    /// incorrectly, the codes here were chosen arbitrarily.
    /// </summary>
    public abstract override string ToString();
}
