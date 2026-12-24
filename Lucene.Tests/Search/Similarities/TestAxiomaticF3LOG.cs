namespace Lucene.Search.Similarities;

public class TestAxiomaticF3LOG : AxiomaticTestCase
{
    protected override Similarity GetAxiomaticModel(float s, int queryLen, float k)
    {
        return new AxiomaticF3LOG(s, queryLen);
    }
}
