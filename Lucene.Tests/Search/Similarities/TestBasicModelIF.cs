namespace Lucene.Search.Similarities;

public class TestBasicModelIF : BasicModelTestCase
{
    protected override BasicModel GetBasicModel()
    {
        return new BasicModelIF();
    }
}
