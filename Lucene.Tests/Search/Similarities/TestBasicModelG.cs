namespace Lucene.Search.Similarities;

public class TestBasicModelG : BasicModelTestCase
{
    protected override BasicModel GetBasicModel()
    {
        return new BasicModelG();
    }
}
