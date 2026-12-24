namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A dense values cursor over a <see cref="DictionaryColumn"/>. Produces exactly <c>Size()</c> ordinals
/// for consecutive batch-local doc-ids starting at 0, one per call to <c>NextOrd()</c>.
/// </para>
/// <para>
/// Each ordinal must be in <c>[0, column.dictionary().length)</c>.
/// </para>
/// <para>
/// Implementations must throw an exception if <c>NextOrd()</c> is called more than <c>Size()</c> times.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class OrdinalsCursor
{
    private readonly int size;
    /// <summary>
    /// Creates a cursor that will produce exactly <c>size</c> ordinals, one per batch-local doc-id in
    /// <c>[0, size)</c>.
    /// </summary>
    protected OrdinalsCursor(int size)
    {
        this.size = size;
    }

    /// <summary>
    /// Total number of ordinals this cursor will produce.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// <para>
    /// Returns the next ordinal. Must not be called more than <see cref="Size()"/> times.
    /// </para>
    /// <para>
    /// The returned value must be in <c>[0, dictionary.length)</c> where <c>dictionary</c> is the
    /// enclosing column's dictionary. The indexing path validates this on every call and throws <see cref="ArgumentException"/> on violation.
    /// </para>
    /// </summary>
    public abstract int NextOrd();
}
