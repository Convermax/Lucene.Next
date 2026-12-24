namespace Lucene.Store;

/// <summary>
/// This exception is thrown when the <c>write.lock</c> could not be released.
/// </summary>
/// <seealso cref="Lock.Dispose()"/>
public class LockReleaseFailedException : IOException
{
    public LockReleaseFailedException(string message) : base(message)
    {
    }

    public LockReleaseFailedException(string message, Exception cause) : base(message, cause)
    {
    }
}
