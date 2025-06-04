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
    /// otherwise IndexOutOfBoundsException is thrown. The returned array may be shared across calls.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract byte[] VectorValue(int ord);
    public abstract override ByteVectorValues Copy();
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
        if (fi != null && fi.HasVectorValues() && fi.GetVectorEncoding() != VectorEncoding.BYTE)
        {
            throw new InvalidOperationException("Unexpected vector encoding (" + fi.GetVectorEncoding() + ") for field " + field + "(expected=" + VectorEncoding.BYTE + ")");
        }
    }

    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector. When the underlying format quantizes
    /// the vectors, this will return a {@link VectorScorer} that scores against the quantized vectors.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(byte[] query)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rescore using the given query vector and the current {@link ByteVectorValues}. This is unique
    /// from scorer() in that it is explicitly for rescoring an existing set of hits and thus will
    /// often utilize the highest fidelity scoring algorithm available. This is useful when the initial
    /// search used a quantized index or an approximate scoring algorithm, and now we want to rescore
    /// the hits using the full fidelity vectors. The default implementation is to call {@link
    /// #scorer(byte[])} assuming that the scorer is already the highest fidelity implementation
    /// available.
    /// </summary>
    /// <param name = "target">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public virtual VectorScorer Rescorer(byte[] target)
    {
        return Scorer(target);
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.BYTE;
    }

    /// <summary>
    /// Creates a {@link ByteVectorValues} from a list of byte arrays.
    /// </summary>
    /// <param name = "vectors">the list of byte arrays</param>
    /// <param name = "dim">the dimension of the vectors</param>
    /// <returns>a {@link ByteVectorValues} instance</returns>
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