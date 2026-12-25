namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Thrown when the xml queryparser encounters invalid syntax/configuration.
/// </summary>
public class ParserException : Exception
{
    public ParserException()
    {
    }

    public ParserException(string message) : base(message)
    {
    }

    public ParserException(string message, Exception cause) : base(message, cause)
    {
    }

    public ParserException(Exception cause) : base(cause?.Message, cause)
    {
    }
}
