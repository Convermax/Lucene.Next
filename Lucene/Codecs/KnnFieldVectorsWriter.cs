using Lucene.Documents.Columns;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Vectors writer for a field.
/// </summary>
/// <typeparam name="T">an array type; the type of vectors to be written</typeparam>
public abstract class KnnFieldVectorsWriter<T> : IKnnFieldVectorsWriter, IAccountable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnFieldVectorsWriter()
    {
    }

    /// <summary>
    /// Add new docID with its vector value to the given field for indexing. Doc IDs must be added in
    /// increasing order.
    /// </summary>
    public abstract void AddValue(int docID, T vectorValue);

    /// <summary>
    /// <para>
    /// Add <c>values.size()</c> vectors for the consecutive doc IDs <c>[firstDocID, firstDocID + values.size())</c>. <c>firstDocID</c> must be greater than every doc ID added so far, and every
    /// vector has exactly <c>values.dimension()</c> elements, which matches the field's dimension.
    /// Implementations must consume exactly <c>values.size()</c> vectors.
    /// </para>
    /// <para>
    /// The cursor may throw while it is being consumed, for example when a vector fails validation.
    /// In that case the documents of the whole batch are marked as deleted, but the writer must remain
    /// in a consistent state: every doc ID it has recorded must have its vector. Validation runs after
    /// the copy, so when <c>VectorValuesCursor.Fill</c> throws, the destination may already hold the
    /// rejected vectors; record doc IDs and vectors only after <c>fill</c> has returned.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddValue"/> once per vector. Override for a more
    /// efficient bulk path. A writer that wraps another field writer should forward this method to it,
    /// otherwise the delegate's override is never reached.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void AddDenseValues(int firstDocID, VectorValuesCursor<T> values)
    {
        int size = values.Count;
        for (int i = 0; i < size; i++)
        {
            AddValue(firstDocID + i, values.Next());
        }
    }

    /// <summary>
    /// Used to copy values being indexed to internal storage.
    /// </summary>
    /// <param name = "vectorValue">an array containing the vector value to add</param>
    /// <returns>a copy of the value; a new array</returns>
    public abstract T CopyValue(T vectorValue);
    public abstract long RamBytesUsed { get; }
}

/// <summary>
/// Vectors writer for a field.
/// </summary>
public interface IKnnFieldVectorsWriter
{
}
