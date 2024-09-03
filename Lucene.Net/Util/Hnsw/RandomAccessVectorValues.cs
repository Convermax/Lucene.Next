using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public interface RandomAccessVectorValues
{
    /// <summary>
    /// Return the number of vector values
    /// </summary>
    int Size();
    /// <summary>
    /// Return the dimension of the returned vector values
    /// </summary>
    int Dimension();
    /// <summary>
    /// Creates a new copy of this {@link RandomAccessVectorValues}. This is helpful when you need to
    /// access different values at once, to avoid overwriting the underlying vector returned.
    /// </summary>
    RandomAccessVectorValues Copy();
    /// <summary>
    /// Returns a slice of the underlying {@link IndexInput} that contains the vector values if
    /// available
    /// </summary>
    IndexInput GetSlice()
    {
        return null;
    }

    /// <summary>
    /// Returns the byte length of the vector values.
    /// </summary>
    int GetVectorByteLength();
    /// <summary>
    /// Translates vector ordinal to the correct document ID. By default, this is an identity function.
    /// </summary>
    /// <param name = "ord">the vector ordinal</param>
    /// <returns>the document Id for that vector ordinal</returns>
    int OrdToDoc(int ord)
    {
        return ord;
    }

    /// <summary>
    /// Returns the {@link Bits} representing live documents. By default, this is an identity function.
    /// </summary>
    /// <param name = "acceptDocs">the accept docs</param>
    /// <returns>the accept docs</returns>
    Bits GetAcceptOrds(Bits acceptDocs)
    {
        return acceptDocs;
    }

    /// <summary>
    /// Float vector values.
    /// </summary>
    public interface Floats : RandomAccessVectorValues
    {
        RandomAccessVectorValues.Floats Copy();
        /// <summary>
        /// Return the vector value indexed at the given ordinal.
        /// </summary>
        /// <param name = "targetOrd">a valid ordinal, &ge; 0 and &lt; {@link #size()}.</param>
        float[] VectorValue(int targetOrd);
        /// <summary>
        /// Returns the vector byte length, defaults to dimension multiplied by float byte size
        /// </summary>
        int GetVectorByteLength()
        {
            return Dimension() * sizeof(float);
        }
    }

    /// <summary>
    /// Byte vector values.
    /// </summary>
    public interface Bytes : RandomAccessVectorValues
    {
        RandomAccessVectorValues.Bytes Copy();
        /// <summary>
        /// Return the vector value indexed at the given ordinal.
        /// </summary>
        /// <param name = "targetOrd">a valid ordinal, &ge; 0 and &lt; {@link #size()}.</param>
        byte[] VectorValue(int targetOrd);
        /// <summary>
        /// Returns the vector byte length, defaults to dimension multiplied by byte size
        /// </summary>
        int GetVectorByteLength()
        {
            return Dimension() * sizeof(byte);
        }
    }

    /// <summary>
    /// Creates a {@link RandomAccessVectorValues.Floats} from a list of float arrays.
    /// </summary>
    /// <param name = "vectors">the list of float arrays</param>
    /// <param name = "dim">the dimension of the vectors</param>
    /// <returns>a {@link RandomAccessVectorValues.Floats} instance</returns>
    static RandomAccessVectorValues.Floats FromFloats(IList<float[]> vectors, int dim)
    {
        return new AnonymousFloats();
    }

    /// <summary>
    /// Creates a {@link RandomAccessVectorValues.Bytes} from a list of byte arrays.
    /// </summary>
    /// <param name = "vectors">the list of byte arrays</param>
    /// <param name = "dim">the dimension of the vectors</param>
    /// <returns>a {@link RandomAccessVectorValues.Bytes} instance</returns>
    static RandomAccessVectorValues.Bytes FromBytes(IList<byte[]> vectors, int dim)
    {
        return new AnonymousBytes();
    }
}