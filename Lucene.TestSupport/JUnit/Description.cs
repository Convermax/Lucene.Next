namespace Lucene.Support;

public class Description
{
    public string GetMethodName()
    {
        //TODO: maybe we need something better
        return "dummy";
    }

    public Type? GetTestClass()
    {
        throw new NotImplementedException();
    }

    public bool IsSuite()
    {
        return true;
    }
}
