namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Standardized measure of distance from independence
/// </para>
/// <para>
/// Described as: "good at tasks that require high recall and high precision, especially against
/// short queries composed of a few words as in the case of Internet searches"
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
