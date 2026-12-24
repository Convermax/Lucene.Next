namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// The smoothed power-law (SPL) distribution for the information-based framework that is described
/// in the original paper.
/// </para>
/// <para>
/// Unlike for DFR, the natural logarithm is used, as it is faster to compute and the original
/// paper does not express any preference to a specific base.
/// </para>
/// <para>
/// WARNING: this model may return very large (effectively infinite) scores for very small tf
/// values.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DistributionSPL : Distribution
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public DistributionSPL()
    {
    }

    public override double Score(BasicStats stats, double tfn, double lambda)
    {
        if (Asserts.Enabled && !(lambda != 1))
            throw new InvalidOperationException("lambda!=1");
        // tfn/(tfn+1) -> 1 - 1/(tfn+1), guaranteed to be non decreasing when tfn increases
        double q = 1 - 1 / (tfn + 1);
        if (q == 1)
        {
            q = MathUtils.NextDown(1.0);
        }

        double pow = Math.Pow(lambda, q);
        if (pow == lambda)
        {
            // this can happen because of floating-point rounding
            // but then we return infinity when taking the log, so we enforce
            // that pow is different from lambda
            if (lambda < 1)
            {
                // x^y > x when x < 1 and y < 1
                pow = MathUtils.NextUp(lambda);
            }
            else
            {
                // x^y < x when x > 1 and y < 1
                pow = MathUtils.NextDown(lambda);
            }
        }

        double fraction = (pow - lambda) / (1 - lambda);
        // Clamp to avoid negative scores due to floating-point rounding errors
        return Math.Max(0.0, -Math.Log(fraction));
    }

    public override string ToString()
    {
        return "SPL";
    }
}
