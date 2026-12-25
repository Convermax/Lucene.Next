namespace Lucene.Documents;

/// <summary>
/// Describes how an <see cref="Lucene.Index.IIndexableField"/> should be inverted for indexing terms and postings.
/// </summary>
public enum InvertableType
{
    /// <summary>
    /// The field should be treated as a single value whose binary content is returned by <c>IndexableField.BinaryValue()</c>. The term frequency is assumed to be one. If you need to index
    /// multiple values, you should pass multiple <see cref="Lucene.Index.IIndexableField"/> instances to the <see cref="Lucene.Index.IndexWriter"/>. If the same value is provided multiple times, the term frequency will be equal to
    /// the number of times that this value occurred in the same document.
    /// </summary>
    BINARY,
    /// <summary>
    /// The field should be inverted through its <c>IndexableField.TokenStream(lucene.analysis.Analyzer, lucene.analysis.TokenStream)</c>.
    /// </summary>
    TOKEN_STREAM
}
