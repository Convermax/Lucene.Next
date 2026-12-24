namespace Lucene.Store;

public class LockObtainFailedException : System.IO.IOException
{
    public LockObtainFailedException(string message) : base(message)
    {
    }

    public LockObtainFailedException(string message, Exception cause) : base(message, cause)
    {
    }
}
