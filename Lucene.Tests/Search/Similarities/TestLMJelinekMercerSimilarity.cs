using J2N;
using Lucene.Tests.Search.Similarities;

namespace Lucene.Search.Similarities;

public class TestLMJelinekMercerSimilarity : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        // smoothing parameter lambda: (0..1]
        float lambda;
        switch (random.NextInt(3))
        {
            case 0:
                // tiny value
                lambda = float.Epsilon;
                break;
            case 1:
                // maximum value
                lambda = 1;
                break;
            default:
                // random value
                lambda = random.NextFloat();
                break;
        }

        return new LMJelinekMercerSimilarity(lambda);
    }
}
