namespace Lucene.Store;

/// <summary>
/// This exception is thrown when the <c>write.lock</c> could not be acquired. This happens
/// when a writer tries to open an index that another writer already has open.
/// </summary>
/// <seealso cref="LockFactory.ObtainLock(Directory, string)"/>
public class LockObtainFailedException : IOException
{
    public LockObtainFailedException(string message) : base(message)
    {
    }

    public LockObtainFailedException(string message, Exception cause) : base(message, cause)
    {
    }
}
