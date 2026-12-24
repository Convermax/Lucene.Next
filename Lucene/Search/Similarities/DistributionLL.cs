namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Log-logistic distribution.
/// </para>
/// <para>
/// Unlike for DFR, the natural logarithm is used, as it is faster to compute and the original
/// paper does not express any preference to a specific base.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DistributionLL : Distribution
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public DistributionLL()
    {
    }

    public override double Score(BasicStats stats, double tfn, double lambda)
    {
        return -Math.Log(lambda / (tfn + lambda));
    }

    public override string ToString()
    {
        return "LL";
    }
}
