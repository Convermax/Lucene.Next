namespace Lucene.Support;

public class UnknownHostException : Exception
{
    public UnknownHostException()
    {
    }

    public UnknownHostException(string message) : base(message)
    {
    }
}
