namespace Lucene.Search.Highlight;

/// <summary>
/// Encodes original text. The Encoder works with the <see cref="IFormatter"/> to generate output.
/// </summary>
public interface IEncoder
{
    /// <param name="originalText">The section of text being output</param>
    string EncodeText(string originalText);
}
