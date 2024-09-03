using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Util.Quantization;
public abstract class QuantizedByteVectorValues : DocIdSetIterator
{
    public abstract float GetScoreCorrectionConstant();
    public abstract byte[] VectorValue();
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
    /// Return a {@link VectorScorer} for the given query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public abstract VectorScorer Scorer(float[] query);
}