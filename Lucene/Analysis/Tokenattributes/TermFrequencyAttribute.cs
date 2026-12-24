namespace Lucene.Analysis.Tokenattributes;

public interface TermFrequencyAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Set the custom term frequency of the current term within one document.
    /// </summary>
    void SetTermFrequency(int termFrequency);
    /// <summary>
    /// Returns the custom term frequency.
    /// </summary>
    int GetTermFrequency();
}
