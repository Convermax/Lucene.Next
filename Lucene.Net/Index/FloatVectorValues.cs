using Lucene.Document;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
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
    /// otherwise IndexOutOfBoundsException is thrown. The returned array may be shared across calls.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract float[] VectorValue(int ord);
    public abstract override FloatVectorValues Copy();
    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref = "IllegalStateException">if {@code field} has vectors, but using a different encoding</exception>
    /// <remarks>
    /// @lucene.internal
    /// @lucene.experimental
    /// </remarks>
    public static void CheckField(LeafReader @in, string field)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null && fi.HasVectorValues() && fi.GetVectorEncoding() != VectorEncoding.FLOAT32)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.GetVectorEncoding() + ") for field " + field + "(expected=" + VectorEncoding.FLOAT32 + ")");
        }
    }

    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector and the current {@link
    /// FloatVectorValues}. When the underlying format quantizes the vectors, this will return a {@link
    /// VectorScorer} that scores against the quantized vectors.
    /// </summary>
    /// <param name = "target">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(float[] target)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current {@link FloatVectorValues}. This is unique
    /// from scorer() in that it is explicitly for rescoring an existing set of hits and thus will
    /// often utilize the highest fidelity scoring algorithm available. This is useful when the initial
    /// search used a quantized index or an approximate search algorithm, and now we want to rescore
    /// the hits using the full fidelity vectors. The default implementation is to call {@link
    /// #scorer(float[])} assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name = "target">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public virtual VectorScorer Rescorer(float[] target)
    {
        return Scorer(target);
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.FLOAT32;
    }

    /// <summary>
    /// Creates a {@link FloatVectorValues} from a list of float arrays.
    /// </summary>
    /// <param name = "vectors">the list of float arrays</param>
    /// <param name = "dim">the dimension of the vectors</param>
    /// <returns>a {@link FloatVectorValues} instance</returns>
    public static FloatVectorValues FromFloats(IList<float[]> vectors, int dim)
    {
        return new AnonymousFloatVectorValues(vectors, dim);
    }

    private sealed class AnonymousFloatVectorValues : FloatVectorValues
    {
        public override int Size()
        {
            return vectors.Count;
        }

        public override int Dimension()
        {
            return dim;
        }

        public override float[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override FloatVectorValues Copy()
        {
            return this;
        }

        public override DocIndexIterator GetEnumerator()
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