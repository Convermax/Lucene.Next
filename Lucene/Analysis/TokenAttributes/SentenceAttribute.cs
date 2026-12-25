namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// This attribute tracks what sentence a given token belongs to as well as potentially other
/// sentence specific attributes.
/// </summary>
public interface ISentenceAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Get the sentence index for the current token
    /// </summary>
    /// <returns>The index of the sentence</returns>
    /// <remarks>See <c>GetSentenceIndex()</c></remarks>
    int GetSentenceIndex();
    /// <summary>
    /// Set the sentence of the current token
    /// </summary>
    /// <remarks>See <c>SetSentenceIndex(int)</c></remarks>
    void SetSentenceIndex(int sentenceIndex);
}
