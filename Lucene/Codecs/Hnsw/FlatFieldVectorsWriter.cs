using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.Hnsw;

public abstract class FlatFieldVectorsWriter<T> : KnnFieldVectorsWriter<T>, FlatFieldVectorsWriter
    where T : class
{
    /// <summary>
    /// </summary>
    /// <returns>a list of vectors to be written</returns>
    public abstract IList<T> GetVectors();
    /// <summary>
    /// Returns a {@link KnnVectorValues} view over the vectors to be written.
    ///
    /// <p>This default implementation uses {@link #getVectors()} and wraps them via {@link
    /// FloatVectorValues#fromFloats} / {@link ByteVectorValues#fromBytes}. Subclasses backed by
    /// alternative storage may override to return a richer view (e.g. one that exposes capability
    /// information to scorers, or avoids heap materialization).
    /// </summary>
    /// <param name = "encoding">the vector encoding/element type</param>
    /// <param name = "dim">the field's declared vector dimension</param>
    public virtual KnnVectorValues AsKnnVectorValues(VectorEncoding encoding, int dim)
    {
        return encoding switch
        {
            VectorEncoding.BYTE => ByteVectorValues.FromBytes((IList<byte[]>)(GetVectors()), dim),
            VectorEncoding.FLOAT16 => Float16VectorValues.FromFloats16((IList<short[]>)(GetVectors()), dim),
            VectorEncoding.FLOAT32 => FloatVectorValues.FromFloats((IList<float[]>)(GetVectors()), dim)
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

    IReadOnlyList<object> FlatFieldVectorsWriter.GetVectors()
    {
        return GetVectors() is IReadOnlyList<object> ro ? ro : new List<object>(GetVectors());
    }
}

public interface FlatFieldVectorsWriter : KnnFieldVectorsWriter, Accountable
{
    void Finish();
    DocsWithFieldSet GetDocsWithFieldSet();
    bool IsFinished();
    IReadOnlyList<object> GetVectors();
}
