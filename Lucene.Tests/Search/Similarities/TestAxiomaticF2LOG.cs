namespace Lucene.Search.Similarities;

public class TestAxiomaticF2LOG : AxiomaticTestCase
{
    protected override Similarity GetAxiomaticModel(float s, int queryLen, float k)
    {
        return new AxiomaticF2LOG(s);
    }
}
