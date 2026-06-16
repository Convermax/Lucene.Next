using Lucene.Index;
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

namespace Lucene.Search;
public interface MultiVectorSimilarity
{
    /// <summary>
    /// Computes similarity between two multi-vectors using provided {@link VectorSimilarityFunction}
    /// 
    /// <p>Provided multi-vectors can have varying number of composing token vectors, but their token
    /// vectors should have the same dimension.
    /// </summary>
    /// <param name = "outer">a multi-vector</param>
    /// <param name = "inner">another multi-vector</param>
    /// <returns>similarity score between two multi-vectors</returns>
    float Compare(float[][] outer, float[][] inner, VectorSimilarityFunction vectorSimilarityFunction);
}