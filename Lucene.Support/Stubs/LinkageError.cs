namespace Lucene.Support;

public class LinkageError : Exception
{
    public LinkageError(string? message) : base(message)
    {
    }

    public LinkageError(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}
