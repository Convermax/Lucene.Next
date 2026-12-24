using Lucene.Tests.Search.Similarities;

namespace Lucene.Search.Similarities;

public class TestIndependenceStandardized : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        return new DFISimilarity(new IndependenceStandardized());
    }
}
