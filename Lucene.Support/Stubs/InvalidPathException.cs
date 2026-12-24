namespace Lucene.Support;

public class InvalidPathException : Exception
{
    private string v;

    public InvalidPathException(string? message, string v) : base(message)
    {
        this.v = v;
    }
}
