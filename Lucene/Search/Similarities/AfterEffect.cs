namespace Lucene.Search.Similarities;

/// <summary>
/// This class acts as the base class for the implementations of the <i>first normalization of the
/// informative content</i> in the DFR framework. This component is also called the <i>after
/// effect</i> and is defined by the formula <i>Inf_2 = 1 - Prob_2</i>, where
/// <i>Prob_2</i> measures the <i>information gain</i>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="DFRSimilarity"/>
public abstract class AfterEffect
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public AfterEffect()
    {
    }

    /// <summary>
    /// Returns the product of the after effect with <c>1+tfn</c>. This may not depend on the value of
    /// <c>tfn</c>.
    /// </summary>
    public abstract double ScoreTimes1pTfn(BasicStats stats);
    /// <summary>
    /// Returns an explanation for the score.
    /// </summary>
    public abstract Explanation Explain(BasicStats stats, double tfn);
    /// <summary>
    /// Subclasses must override this method to return the code of the after effect formula. Refer to
    /// the original paper for the list.
    /// </summary>
    public abstract override string ToString();
}
