namespace Lucene.Search.Similarities;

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
