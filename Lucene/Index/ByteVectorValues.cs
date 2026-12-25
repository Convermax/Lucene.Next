using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// This class provides access to per-document floating point vector values indexed as <see cref="Lucene.Documents.KnnByteVectorField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ByteVectorValues : KnnVectorValues
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected ByteVectorValues()
    {
    }

    /// <summary>
    /// Return the vector value for the given vector ordinal which must be in [0, size() - 1],
    /// otherwise IndexOutOfRangeException is thrown. The returned array may be shared across calls.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract byte[] VectorValue(int ord);
    public abstract override ByteVectorValues Copy();
    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref="InvalidOperationException">if <c>field</c> has vectors, but using a different encoding</exception>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.
    /// This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static void CheckField(LeafReader @in, string field)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null && fi.HasVectorValues() && fi.GetVectorEncoding() != VectorEncoding.Byte)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.GetVectorEncoding().Name() + ") for field " + field + "(expected=" + VectorEncoding.Byte.Name() + ")");
        }
    }

    /// <summary>
    /// Return a <see cref="IVectorScorer"/> for the given query vector. When the underlying format quantizes
    /// the vectors, this will return a <see cref="IVectorScorer"/> that scores against the quantized vectors.
    /// </summary>
    /// <param name="query">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    public virtual IVectorScorer Scorer(byte[] query)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current <see cref="ByteVectorValues"/>. This is unique
    /// from scorer() in that it is explicitly for rescoring an existing set of hits and thus will
    /// often utilize the highest fidelity scoring algorithm available. This is useful when the initial
    /// search used a quantized index or an approximate scoring algorithm, and now we want to rescore
    /// the hits using the full fidelity vectors. The default implementation is to call <see cref="Scorer(byte[])"/> assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name="target">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual IVectorScorer Rescorer(byte[] target)
    {
        return Scorer(target);
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.Byte;
    }

    /// <summary>
    /// Creates a <see cref="ByteVectorValues"/> from a list of byte arrays.
    /// </summary>
    /// <param name="vectors">the list of byte arrays</param>
    /// <param name="dim">the dimension of the vectors</param>
    /// <returns>a <see cref="ByteVectorValues"/> instance</returns>
    public static ByteVectorValues FromBytes(IList<byte[]> vectors, int dim)
    {
        return new AnonymousByteVectorValues(vectors, dim);
    }

    private sealed class AnonymousByteVectorValues : ByteVectorValues
    {
        public override int Size()
        {
            return vectors.Count;
        }

        public override int Dimension()
        {
            return dim;
        }

        public override byte[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override ByteVectorValues Copy()
        {
            return this;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        private readonly IList<byte[]> vectors;
        private readonly int dim;
        public AnonymousByteVectorValues(IList<byte[]> vectors, int dim)
        {
            this.vectors = vectors;
            this.dim = dim;
        }
    }
}
