using J2N;
using Lucene.Tests.Search.Similarities;

namespace Lucene.Search.Similarities;

public abstract class AxiomaticTestCase : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        // axiomatic parameter s
        float s;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                s = 0;
                break;
            case 1:
                // tiny value
                s = float.Epsilon;
                break;
            case 2:
                // maximum value
                s = 1;
                break;
            default:
                // random value
                s = random.NextFloat();
                break;
        }

        // axiomatic query length
        int queryLen;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                queryLen = 0;
                break;
            case 1:
                // tiny value
                queryLen = 1;
                break;
            case 2:
                // maximum value
                queryLen = int.MaxValue;
                break;
            default:
                // random value
                queryLen = random.NextInt(int.MaxValue);
                break;
        }

        // axiomatic parameter k
        float k;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                k = 0;
                break;
            case 1:
                // tiny value
                k = float.Epsilon;
                break;
            case 2:
                // maximum value
                k = 1;
                break;
            default:
                // random value
                k = random.NextFloat();
                break;
        }

        return GetAxiomaticModel(s, queryLen, k);
    }

    protected abstract Similarity GetAxiomaticModel(float s, int queryLen, float k);
}
