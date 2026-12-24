namespace Lucene.Support;

public class DataFormatException : FormatException
{
    public DataFormatException(string? message, Exception? cause) : base(message, cause)
    {
    }
}
