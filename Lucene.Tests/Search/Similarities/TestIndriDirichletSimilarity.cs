using J2N;
using Lucene.Tests.Search.Similarities;

namespace Lucene.Search.Similarities;

public class TestIndriDirichletSimilarity : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        // smoothing parameter mu, unbounded
        float mu;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                mu = 0;
                break;
            case 1:
                // tiny value
                mu = float.Epsilon;
                break;
            case 2:
                // maximum value
                // we just limit the test to "reasonable" mu values but don't enforce
                // this anywhere.
                mu = int.MaxValue;
                break;
            default:
                // random value
                mu = int.MaxValue * random.NextFloat();
                break;
        }

        return new IndriDirichletSimilarity(mu);
    }
}
