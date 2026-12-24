namespace Lucene.Search.Similarities;

public class TestBasicModelIne : BasicModelTestCase
{
    protected override BasicModel GetBasicModel()
    {
        return new BasicModelIne();
    }
}
