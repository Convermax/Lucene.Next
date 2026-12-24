namespace J2N;

public class CompletionException : Exception
{
    public CompletionException(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}
