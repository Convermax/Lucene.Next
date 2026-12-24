namespace Lucene.Documents;

public enum InvertableType
{
    /// <summary>
    /// The field should be treated as a single value whose binary content is returned by {@link
    /// IndexableField#binaryValue()}. The term frequency is assumed to be one. If you need to index
    /// multiple values, you should pass multiple {@link IndexableField} instances to the {@link
    /// IndexWriter}. If the same value is provided multiple times, the term frequency will be equal to
    /// the number of times that this value occurred in the same document.
    /// </summary>
    BINARY,
    /// <summary>
    /// The field should be inverted through its {@link
    /// IndexableField#tokenStream(lucene.analysis.Analyzer,
    /// lucene.analysis.TokenStream)}.
    /// </summary>
    TOKEN_STREAM
}
