using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Represents a single field for indexing. IndexWriter consumes Iterable&lt;IndexableField&gt; as a
/// document.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IIndexableField
{
    /// <summary>
    /// Field name
    /// </summary>
    string Name { get; }
    /// <summary>
    /// <see cref="IIndexableFieldType"/> describing the properties of this field.
    /// </summary>
    IIndexableFieldType FieldType { get; }
    /// <summary>
    /// Creates the TokenStream used for indexing this field. If appropriate, implementations should
    /// use the given Analyzer to create the TokenStreams.
    /// </summary>
    /// <param name = "analyzer">Analyzer that should be used to create the TokenStreams from</param>
    /// <param name = "reuse">TokenStream for a previous instance of this field <b>name</b>. This allows custom
    ///     field types (like StringField and NumericField) that do not use the analyzer to still have
    ///     good performance. Note: the passed-in type may be inappropriate, for example if you mix up
    ///     different types of Fields for the same field name. So it's the responsibility of the
    ///     implementation to check.</param>
    /// <returns>TokenStream value for indexing the document. Should always return a non-null value if
    ///     the field is to be indexed</returns>
    TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse);
    /// <summary>
    /// Non-null if this field has a binary value
    /// </summary>
    BytesRef BinaryValue { get; }
    /// <summary>
    /// Non-null if this field has a string value
    /// </summary>
    string StringValue { get; }
    /// <summary>
    /// Non-null if this field has a string value
    /// </summary>
    ICharSequence CharSequenceValue => CharBuffer.Wrap(StringValue);

    /// <summary>
    /// Non-null if this field has a Reader value
    /// </summary>
    TextReader ReaderValue { get; }
    /// <summary>
    /// Non-null if this field has a numeric value
    /// </summary>
    Number NumericValue { get; }
    /// <summary>
    /// Stored value. This method is called to populate stored fields and must return a non-null value
    /// if the field stored.
    /// </summary>
    StoredValue StoredValue { get; }
    /// <summary>
    /// Describes how this field should be inverted. This must return a non-null value if the field
    /// indexes terms and postings.
    /// </summary>
    InvertableType? InvertableType { get; }
}
