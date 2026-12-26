namespace Lucene.Search.Highlight;

/// <summary>
/// Exception thrown if TokenStream Tokens are incompatible with provided text
/// </summary>
public class InvalidTokenOffsetsException : Exception
{
    public InvalidTokenOffsetsException(string message) : base(message)
    {
    }
}
