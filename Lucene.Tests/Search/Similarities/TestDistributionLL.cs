namespace Lucene.Search.Similarities;

public class TestDistributionLL : DistributionTestCase
{
    protected override Distribution GetDistribution()
    {
        return new DistributionLL();
    }
}
