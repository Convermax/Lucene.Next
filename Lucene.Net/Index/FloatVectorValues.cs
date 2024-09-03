using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public abstract class FloatVectorValues : DocIdSetIterator
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FloatVectorValues()
    {
    }

    /// <summary>
    /// Return the dimension of the vectors
    /// </summary>
    public abstract int Dimension();
    /// <summary>
    /// Return the number of vectors for this field.
    /// </summary>
    /// <returns>the number of vectors returned by this iterator</returns>
    public abstract int Size();
    public override long Cost()
    {
        return Size();
    }

    /// <summary>
    /// Return the vector value for the current document ID. It is illegal to call this method when the
    /// iterator is not positioned: before advancing, or after failing to advance. The returned array
    /// may be shared across calls, re-used, and modified as the iterator advances.
    /// </summary>
    /// <returns>the vector value</returns>
    public abstract float[] VectorValue();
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
    /// FloatVectorValues}. The iterator for the scorer is not the same instance as the iterator for
    /// this {@link FloatVectorValues}. It is a copy, and iteration over the scorer will not affect the
    /// iteration of this {@link FloatVectorValues}.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public abstract VectorScorer Scorer(float[] query);
}