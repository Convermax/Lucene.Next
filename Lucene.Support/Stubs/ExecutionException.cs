namespace Lucene.Support;

public class ExecutionException : Exception
{
    public ExecutionException()
    {
    }

    public ExecutionException(Exception cause) : base(cause.ToString(), cause)
    {
    }
}
