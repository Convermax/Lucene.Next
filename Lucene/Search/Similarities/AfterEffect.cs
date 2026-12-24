namespace Lucene.Search.Similarities;

public abstract class AfterEffect
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public AfterEffect()
    {
    }

    /// <summary>
    /// Returns the product of the after effect with {@code 1+tfn}. This may not depend on the value of
    /// {@code tfn}.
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
