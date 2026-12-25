using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// This class provides access to per-document float16 vector values indexed as <see cref="Lucene.Documents.KnnFloat16VectorField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Float16VectorValues : KnnVectorValues
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected Float16VectorValues()
    {
    }

    /// <summary>
    /// Return the vector value for the given vector ordinal which must be in [0, size() - 1],
    /// otherwise IndexOutOfBoundsException is thrown. The returned array may be shared across calls.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract short[] VectorValue(int ord);

    public abstract override Float16VectorValues Copy();

    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref="InvalidOperationException">if <c>field</c> has vectors, but using a different encoding</exception>
    /// <remarks>
    /// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
    /// <para>This API is experimental and might change in incompatible ways in the next release.</para>
    /// </remarks>
    public static void CheckField(LeafReader @in, string field)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null && fi.HasVectorValues() && fi.GetVectorEncoding() != VectorEncoding.Float16)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.GetVectorEncoding().Name() + ") for field " + field + "(expected=" + VectorEncoding.Float16.Name() + ")");
        }
    }

    /// <summary>
    /// Return a <see cref="IVectorScorer"/> for the given query vector and the current <see cref="Float16VectorValues"/>. When the underlying format quantizes the vectors, this will return a
    /// <see cref="IVectorScorer"/> that scores against the quantized vectors.
    /// </summary>
    /// <param name="target">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    public virtual IVectorScorer Scorer(short[] target)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current <see cref="Float16VectorValues"/>. This is
    /// unique from scorer() in that it is explicitly for rescoring an existing set of hits and thus
    /// will often utilize the highest fidelity scoring algorithm available. This is useful when the
    /// initial search used a quantized index or an approximate search algorithm, and now we want to
    /// rescore the hits using the full fidelity vectors. The default implementation is to call <see cref="Scorer(short[])"/> assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name="target">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual IVectorScorer Rescorer(short[] target)
    {
        return Scorer(target);
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.Float16;
    }

    /// <summary>
    /// Creates a <see cref="Float16VectorValues"/> from a list of float16 vectors.
    /// </summary>
    /// <param name="vectors">the list of float16 vectors, each stored as a <c>short[]</c></param>
    /// <param name="dim">the dimension of the vectors</param>
    /// <returns>a <see cref="Float16VectorValues"/> instance</returns>
    public static Float16VectorValues FromFloats16(IList<short[]> vectors, int dim)
    {
        return new AnonymousFloat16VectorValues(vectors, dim);
    }

    private sealed class AnonymousFloat16VectorValues(IList<short[]> vectors, int dim) : Float16VectorValues
    {
        public override int Size()
        {
            return vectors.Count;
        }

        public override int Dimension()
        {
            return dim;
        }

        public override short[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override Float16VectorValues Copy()
        {
            return this;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }
    }
}
