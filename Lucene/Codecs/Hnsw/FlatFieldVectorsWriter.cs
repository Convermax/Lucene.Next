using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Vectors' writer for a field
/// </summary>
/// <typeparam name="T">an array type; the type of vectors to be written</typeparam>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FlatFieldVectorsWriter<T> : KnnFieldVectorsWriter<T>, IFlatFieldVectorsWriter
    where T : class
{
    /// <summary>
    /// </summary>
    /// <returns>a list of vectors to be written</returns>
    public abstract IList<T> GetVectors();
    /// <summary>
    /// <para>
    /// Returns a <see cref="KnnVectorValues"/> view over the vectors to be written.
    /// </para>
    /// <para>
    /// This default implementation uses <see cref="GetVectors()"/> and wraps them via <c>FloatVectorValues.FromFloats</c> / <c>ByteVectorValues.FromBytes</c>. Subclasses backed by
    /// alternative storage may override to return a richer view (e.g. one that exposes capability
    /// information to scorers, or avoids heap materialization).
    /// </para>
    /// </summary>
    /// <param name="encoding">the vector encoding/element type</param>
    /// <param name="dim">the field's declared vector dimension</param>
    public virtual KnnVectorValues AsKnnVectorValues(VectorEncoding encoding, int dim)
    {
        return encoding switch
        {
            VectorEncoding.Byte => ByteVectorValues.FromBytes((IList<byte[]>)GetVectors(), dim),
            VectorEncoding.Float16 => Float16VectorValues.FromFloats16((IList<short[]>)GetVectors(), dim),
            VectorEncoding.Float32 => FloatVectorValues.FromFloats((IList<float[]>)GetVectors(), dim)
        };
    }

    /// <summary>
    /// </summary>
    /// <returns>the docsWithFieldSet for the field writer</returns>
    public abstract DocsWithFieldSet GetDocsWithFieldSet();
    /// <summary>
    /// indicates that this writer is done and no new vectors are allowed to be added
    /// </summary>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract void Finish();
    /// <summary>
    /// </summary>
    /// <returns>true if the writer is done and no new vectors are allowed to be added</returns>
    public abstract bool IsFinished();

    /// <returns>a list of vectors to be written</returns>
    IReadOnlyList<object> IFlatFieldVectorsWriter.GetVectors()
    {
        return GetVectors() is IReadOnlyList<object> ro ? ro : new List<object>(GetVectors());
    }
}

/// <summary>
/// Vectors' writer for a field
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IFlatFieldVectorsWriter : IKnnFieldVectorsWriter, IAccountable
{
    /// <summary>
    /// indicates that this writer is done and no new vectors are allowed to be added
    /// </summary>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    void Finish();
    /// <returns>the docsWithFieldSet for the field writer</returns>
    DocsWithFieldSet GetDocsWithFieldSet();
    /// <returns>true if the writer is done and no new vectors are allowed to be added</returns>
    bool IsFinished();
    /// <returns>a list of vectors to be written</returns>
    IReadOnlyList<object> GetVectors();
}
