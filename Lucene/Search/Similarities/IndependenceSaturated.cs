namespace Lucene.Search.Similarities;

public class IndependenceSaturated : Independence
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IndependenceSaturated()
    {
    }

    public override double Score(double freq, double expected)
    {
        return (freq - expected) / expected;
    }

    public override string ToString()
    {
        return "Saturated";
    }
}
