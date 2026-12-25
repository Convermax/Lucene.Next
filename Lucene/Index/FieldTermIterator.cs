using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Iterates over terms in across multiple fields. The caller must check <c>Field</c> after each
/// <c>Next</c> to see if the field changed, but <c>==</c> can be used since the iterator
/// implementation ensures it will use the same String instance for a given field.
/// </summary>
public abstract class FieldTermIterator : IBytesRefIterator
{
    /// <summary>
    /// Returns current field. This method should not be called after iteration is done. Note that you
    /// may use == to detect a change in field.
    /// </summary>
    internal abstract string Field { get; }
    public abstract BytesRef Next();
}
