namespace Lucene.Store;

/// <summary>
/// This exception is thrown when there is an attempt to access something that has already been
/// closed.
/// </summary>
public class AlreadyClosedException : InvalidOperationException
{
    public AlreadyClosedException(string message) : base(message)
    {
    }

    public AlreadyClosedException(string message, Exception cause) : base(message, cause)
    {
    }
}
