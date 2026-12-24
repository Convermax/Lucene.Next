namespace Lucene.Search.Similarities;

public class TestAxiomaticF1LOG : AxiomaticTestCase
{
    protected override Similarity GetAxiomaticModel(float s, int queryLen, float k)
    {
        return new AxiomaticF1LOG(s);
    }
}
