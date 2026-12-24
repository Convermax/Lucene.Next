namespace Lucene.Store;

public class LockReleaseFailedException : IOException
{
    public LockReleaseFailedException(string message) : base(message)
    {
    }

    public LockReleaseFailedException(string message, Exception cause) : base(message, cause)
    {
    }
}
