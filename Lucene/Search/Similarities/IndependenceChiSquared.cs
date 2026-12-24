namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Normalized chi-squared measure of distance from independence
/// </para>
/// <para>
/// Described as: "can be used for tasks that require high precision, against both short and long
/// queries."
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
