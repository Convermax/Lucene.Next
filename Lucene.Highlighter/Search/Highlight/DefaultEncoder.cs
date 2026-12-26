namespace Lucene.Search.Highlight;

/// <summary>
/// Simple <see cref="IEncoder"/> implementation that does not modify the output
/// </summary>
public class DefaultEncoder : IEncoder
{
    public DefaultEncoder()
    {
    }

    public virtual string EncodeText(string originalText)
    {
        return originalText;
    }
}
