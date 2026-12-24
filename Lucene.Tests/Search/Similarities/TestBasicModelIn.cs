namespace Lucene.Search.Similarities;

public class TestBasicModelIn : BasicModelTestCase
{
    protected override BasicModel GetBasicModel()
    {
        return new BasicModelIn();
    }
}
