namespace Lucene.Search.Similarities;

public class TestAxiomaticF3EXP : AxiomaticTestCase
{
    protected override Similarity GetAxiomaticModel(float s, int queryLen, float k)
    {
        return new AxiomaticF3EXP(s, queryLen);
    }
}
