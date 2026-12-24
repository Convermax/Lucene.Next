namespace Lucene.Support;

public class ConcurrentModificationException : Exception
{
    public ConcurrentModificationException(string message) : base(message)
    {
    }
}
