namespace Lucene.Store;

public class AlreadyClosedException : InvalidOperationException
{
    public AlreadyClosedException(string message) : base(message)
    {
    }

    public AlreadyClosedException(string message, Exception cause) : base(message, cause)
    {
    }
}
