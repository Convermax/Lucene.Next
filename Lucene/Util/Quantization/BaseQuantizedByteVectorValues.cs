using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Util.Quantization;
public abstract class BaseQuantizedByteVectorValues : ByteVectorValues, HasIndexSlice
{
    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(float[] query)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Return a {@link VectorScorer} for the given fp16 query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(short[] query)
    {
        throw new NotSupportedException();
    }

    public virtual IndexInput GetSlice()
    {
        return null;
    }
}