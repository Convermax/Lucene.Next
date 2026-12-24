namespace Lucene.Search.Similarities;

public class TestAxiomaticF1EXP : AxiomaticTestCase
{
    protected override Similarity GetAxiomaticModel(float s, int queryLen, float k)
    {
        return new AxiomaticF1EXP(s, k);
    }
}
