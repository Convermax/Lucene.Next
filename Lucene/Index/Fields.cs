using System.Collections;

namespace Lucene.Index;

/// <summary>
/// Provides a <see cref="GetTerms"/> index for fields that have it, and lists which fields do. This is
/// primarily an internal/experimental API (see <see cref="Lucene.Codecs.FieldsProducer"/>), although it is also used to
/// expose the set of term vectors per document.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Fields : IEnumerable<string>
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected Fields()
    {
    }

    /// <summary>
    /// Returns an iterator that will step through all fields names. This will not return null.
    /// </summary>
    public abstract IEnumerator<string> GetEnumerator();
    /// <summary>
    /// Get the <see cref="Lucene.Index.Terms"/> for this field. This will return null if the field does not exist.
    /// </summary>
    public abstract Terms GetTerms(string field);
    /// <summary>
    /// Returns the number of fields or -1 if the number of distinct field names is unknown. If &gt;=
    /// 0, <see cref="GetEnumerator"/> will return as many field names.
    /// </summary>
    public abstract int Count { get; }
    /// <summary>
    /// Returns an iterator that will step through all fields names. This will not return null.
    /// </summary>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
