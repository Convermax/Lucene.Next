namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A values cursor over a dense <c>VectorColumn</c>. The cursor produces exactly <c>Size()</c>
/// vectors of <c>Dimension()</c> elements each, for consecutive batch-local doc-ids starting at 0.
/// Vectors are consumed one at a time with <c>Next()</c> or in bulk with <c>Fill</c>.
/// </para>
/// <para>
/// The type parameter <c>T</c> is the vector array type: <c>float[]</c>, <c>short[]</c>
/// (float16 bits) or <c>byte[]</c>, matching the column's <c>VectorColumn</c> type parameter.
/// </para>
/// <para>
/// Implementations must throw an exception if more than <c>Size()</c> vectors are consumed
/// across <c>Next()</c> and <c>Fill</c>.
/// </para>
/// </summary>
/// <remarks>
/// <para>"&gt;the vector array type</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class VectorValuesCursor<T>
{
    private readonly int size;
    private readonly int dimension;

    /// <summary>
    /// <para>
    /// Creates a cursor that will produce exactly <c>size</c> vectors of <c>dimension</c> elements,
    /// one per batch-local doc-id in <c>[0, size)</c>. Both are fixed for the cursor's lifetime:
    /// <c>size</c> must equal the dense column's <c>numDocs</c> and <c>dimension</c> must equal the
    /// field type's <c>vectorDimension()</c>.
    /// </para>
    /// <para>
    /// Lucene's internal indexing paths will not consume past <c>size</c> across <see cref="Next()"/>
    /// and <see cref="Fill"/>. Defensive throws on overrun are still encouraged to catch misuse from
    /// external callers.
    /// </para>
    /// </summary>
    protected VectorValuesCursor(int size, int dimension)
    {
        if (size < 0)
        {
            throw new ArgumentException("size must be >= 0; got " + size);
        }

        if (dimension <= 0)
        {
            throw new ArgumentException("dimension must be > 0; got " + dimension);
        }

        this.size = size;
        this.dimension = dimension;
    }

    /// <summary>
    /// Total number of vectors this cursor will produce.
    /// </summary>
    public int Size()
    {
        return size;
    }

    /// <summary>
    /// Number of elements in each vector.
    /// </summary>
    public int Dimension()
    {
        return dimension;
    }

    /// <summary>
    /// Returns the next vector, which must have exactly <see cref="Dimension()"/> elements. The returned
    /// array may be reused by the cursor, so it is only valid until the next call to <see cref="Next()"/>
    /// or <see cref="Fill"/>. Must not be called more than <see cref="Size()"/> times.
    /// </summary>
    public abstract T Next();

    /// <summary>
    /// <para>
    /// Bulk-fill the next <c>count</c> vectors into <c>dst</c>, advancing the cursor by <c>count</c>. The vectors are written in flat row-major order: <c>count * dimension()</c> elements
    /// starting at element <c>dstOffset</c>, so vector <c>i</c> occupies <c>[dstOffset + i * dimension(), dstOffset + (i + 1) * dimension())</c>. Combined <see cref="Next()"/> and <c>fill</c>
    /// calls must not consume more than <see cref="Size()"/> vectors.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="Next()"/> in a loop, checks that each vector has
    /// <see cref="Dimension()"/> elements, and copies it with <c>System.Arraycopy</c>. Override to provide
    /// a more efficient bulk fill, for example a single <c>System.Arraycopy</c> from a flat backing
    /// array; such overrides take responsibility for every vector having <see cref="Dimension()"/>
    /// elements, since the indexing chain only validates the values written to <c>dst</c>.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">if a vector returned by <see cref="Next()"/> does not have <see cref="Dimension()"/> elements</exception>
    public virtual void Fill(T dst, int dstOffset, int count)
    {
        for (int i = 0; i < count; i++)
        {
            T vector = Next();
            int length = ((Array)(object)vector).Length;
            if (length != dimension)
            {
                throw new ArgumentException("expected dimension " + dimension + " but got vector of length " + length);
            }

            Array.Copy((Array)(object)vector, 0, (Array)(object)dst, dstOffset + i * dimension, dimension);
        }
    }
}
