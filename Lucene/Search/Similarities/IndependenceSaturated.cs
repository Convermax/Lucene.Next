namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Saturated measure of distance from independence
/// </para>
/// <para>
/// Described as: "for tasks that require high recall against long queries"
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
