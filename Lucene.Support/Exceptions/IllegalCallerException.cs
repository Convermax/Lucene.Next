namespace Lucene.Support;

public class IllegalCallerException : Exception
{
    public IllegalCallerException(string name) : base(name)
    {
    }
}
