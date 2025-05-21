using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Util.Quantization;
public abstract class QuantizedByteVectorValues : ByteVectorValues, HasIndexSlice
{
    public virtual ScalarQuantizer GetScalarQuantizer()
    {
        throw new NotSupportedException();
    }

    public abstract float GetScoreCorrectionConstant(int ord);
    /// <summary>
    /// Return a {@link VectorScorer} for the given query vector.
    /// </summary>
    /// <param name = "query">the query vector</param>
    /// <returns>a {@link VectorScorer} instance or null</returns>
    public virtual VectorScorer Scorer(float[] query)
    {
        throw new NotSupportedException();
    }

    public override QuantizedByteVectorValues Copy()
    {
        return this;
    }

    public virtual IndexInput GetSlice()
    {
        return null;
    }
}