using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// This class provides access to per-document floating point vector values indexed as <see cref="Lucene.Documents.KnnFloatVectorField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FloatVectorValues : KnnVectorValues
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FloatVectorValues()
    {
    }

    /// <summary>
    /// Return the vector value for the given vector ordinal which must be in [0, size() - 1],
    /// otherwise IndexOutOfRangeException is thrown. The returned array may be shared across calls.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract float[] GetVectorValue(int ord);
    public abstract override FloatVectorValues Copy();
    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref="InvalidOperationException">if <c>field</c> has vectors, but using a different encoding</exception>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.
    /// This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static void CheckField(LeafReader @in, string field)
    {
        FieldInfo fi = @in.FieldInfos.GetFieldInfo(field);
        if (fi != null && fi.HasVectorValues && fi.VectorEncoding != VectorEncoding.Float32)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.VectorEncoding.Name() + ") for field " + field + "(expected=" + VectorEncoding.Float32.Name() + ")");
        }
    }

    /// <summary>
    /// Return a <see cref="IVectorScorer"/> for the given query vector and the current <see cref="FloatVectorValues"/>. When the underlying format quantizes the vectors, this will return a <see cref="IVectorScorer"/> that scores against the quantized vectors.
    /// </summary>
    /// <param name="target">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    public virtual IVectorScorer GetScorer(float[] target)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current <see cref="FloatVectorValues"/>. This is unique
    /// from GetScorer() in that it is explicitly for rescoring an existing set of hits and thus will
    /// often utilize the highest fidelity scoring algorithm available. This is useful when the initial
    /// search used a quantized index or an approximate search algorithm, and now we want to rescore
    /// the hits using the full fidelity vectors. The default implementation is to call <see cref="GetScorer(float[])"/> assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name="target">the query vector</param>
    /// <returns>a <see cref="IVectorScorer"/> instance or null</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual IVectorScorer GetRescorer(float[] target)
    {
        return GetScorer(target);
    }

    public override VectorEncoding Encoding => VectorEncoding.Float32;

    /// <summary>
    /// Whether <see cref="GetVectorValue"/> gives an array for each vector that stays as it is, and not one that the next call writes to again.
    /// </summary>
    internal virtual bool HasArrays => false;

    /// <summary>
    /// Creates a <see cref="FloatVectorValues"/> from a list of float arrays.
    /// </summary>
    /// <param name="vectors">the list of float arrays</param>
    /// <param name="dim">the dimension of the vectors</param>
    /// <returns>a <see cref="FloatVectorValues"/> instance</returns>
    public static FloatVectorValues FromFloats(IList<float[]> vectors, int dim)
    {
        return new AnonymousFloatVectorValues(vectors, dim);
    }

    private sealed class AnonymousFloatVectorValues : FloatVectorValues
    {
        public override int Count => vectors.Count;

        public override int Dimension => dim;

        internal override bool HasArrays => true;

        public override float[] GetVectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override FloatVectorValues Copy()
        {
            return this;
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateDenseIterator();
        }

        private readonly IList<float[]> vectors;
        private readonly int dim;
        public AnonymousFloatVectorValues(IList<float[]> vectors, int dim)
        {
            this.vectors = vectors;
            this.dim = dim;
        }
    }
}
