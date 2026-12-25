namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// This attribute tracks what sentence a given token belongs to as well as potentially other
/// sentence specific attributes.
/// </summary>
public interface ISentenceAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Gets or sets the sentence of the current token
    /// </summary>
    int SentenceIndex { get; set; }
}
