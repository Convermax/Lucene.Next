namespace Lucene.Support;

public class RejectedExecutionException : Exception
{
    public RejectedExecutionException(string? message) : base(message)
    {
    }
}
