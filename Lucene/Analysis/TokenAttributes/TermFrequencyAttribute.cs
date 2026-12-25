namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Sets the custom term frequency of a term within one document. If this attribute is present in
/// your analysis chain for a given field, that field must be indexed with <see cref="Lucene.Index.IndexOptions.DOCS_AND_FREQS"/>.
/// </summary>
public interface ITermFrequencyAttribute : Lucene.Util.IAttribute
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
