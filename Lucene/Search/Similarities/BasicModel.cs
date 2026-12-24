namespace Lucene.Search.Similarities;

public abstract class BasicModel
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public BasicModel()
    {
    }

    /// <summary>
    /// Returns the informative content score combined with the after effect, more specifically {@code
    /// informationContentScore * aeTimes1pTfn / (1 + tfn)}. This function must be non-decreasing with
    /// {@code tfn}.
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
