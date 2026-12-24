namespace Lucene.Search.Similarities;

public class IndependenceStandardized : Independence
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IndependenceStandardized()
    {
    }

    public override double Score(double freq, double expected)
    {
        return (freq - expected) / Math.Sqrt(expected);
    }

    public override string ToString()
    {
        return "Standardized";
    }
}
