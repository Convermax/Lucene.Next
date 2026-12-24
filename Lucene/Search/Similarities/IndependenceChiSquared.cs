namespace Lucene.Search.Similarities;

public class IndependenceChiSquared : Independence
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IndependenceChiSquared()
    {
    }

    public override double Score(double freq, double expected)
    {
        return (freq - expected) * (freq - expected) / expected;
    }

    public override string ToString()
    {
        return "ChiSquared";
    }
}
