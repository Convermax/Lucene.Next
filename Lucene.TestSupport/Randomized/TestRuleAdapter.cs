namespace Lucene.Support;

public class TestRuleAdapter
{
    protected virtual void AfterAlways(IList<Exception> errors)
    {
        throw new NotImplementedException();
    }

    protected virtual void Before()
    {
    }
}
