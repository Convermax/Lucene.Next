using J2N;

namespace Lucene.Search.Similarities;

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
    /// Explains the score. Returns the name of the model only, since both {@code tfn} and {@code
    /// lambda} are explained elsewhere.
    /// </summary>
    public virtual Explanation Explain(BasicStats stats, double tfn, double lambda)
    {
        return Explanation.Match((float)(Score(stats, tfn, lambda)), GetType().GetSimpleName());
    }

    /// <summary>
    /// Subclasses must override this method to return the name of the distribution.
    /// </summary>
    public abstract override string ToString();
}
