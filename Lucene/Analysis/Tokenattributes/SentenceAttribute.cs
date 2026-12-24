namespace Lucene.Analysis.Tokenattributes;

public interface SentenceAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Get the sentence index for the current token
    /// </summary>
    /// <returns>The index of the sentence</returns>
    /// <remarks>@see#getSentenceIndex()</remarks>
    int GetSentenceIndex();
    /// <summary>
    /// Set the sentence of the current token
    /// </summary>
    /// <remarks>@see#setSentenceIndex(int sentenceIndex)</remarks>
    void SetSentenceIndex(int sentenceIndex);
}
