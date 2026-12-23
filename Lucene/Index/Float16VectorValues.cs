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
/// <summary>
/// This class provides access to per-document float16 vector values indexed as {@link
/// KnnFloat16VectorField}.
/// </summary>
/// <remarks>@lucene.experimental</remarks>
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
    /// <exception cref = "IllegalStateException">if {@code field} has vectors, but using a different encoding</exception>
    /// <remarks>@lucene.internal</remarks>
    /// <remarks>@lucene.experimental</remarks>
    public static void CheckField(LeafReader @in, string field)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null && fi.HasVectorValues() && fi.GetVectorEncoding() != VectorEncoding.FLOAT16)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.GetVectorEncoding() + ") for field " + field + "(expected=" + VectorEncoding.FLOAT16 + ")");
        }
    }

    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector and the current {@link
    /// Float16VectorValues}. When the underlying format quantizes the vectors, this will return a
    /// {@link VectorScorer} that scores against the quantized vectors.
    /// </summary>
    /// <param name = "target">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(short[] target)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current {@link Float16VectorValues}. This is
    /// unique from scorer() in that it is explicitly for rescoring an existing set of hits and thus
    /// will often utilize the highest fidelity scoring algorithm available. This is useful when the
    /// initial search used a quantized index or an approximate search algorithm, and now we want to
    /// rescore the hits using the full fidelity vectors. The default implementation is to call {@link
    /// #scorer(short[])} assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name = "target">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public virtual VectorScorer Rescorer(short[] target)
    {
        return Scorer(target);
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.FLOAT16;
    }

    /// <summary>
    /// Creates a {@link Float16VectorValues} from a list of float16 vectors.
    /// </summary>
    /// <param name = "vectors">the list of float16 vectors, each stored as a {@code short[]}</param>
    /// <param name = "dim">the dimension of the vectors</param>
    /// <returns>a {@link Float16VectorValues} instance</returns>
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
