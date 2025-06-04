using Lucene.Internal.Vectorization;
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

namespace Lucene.Codecs.Hnsw;
public sealed class FlatVectorScorerUtil
{
    private static readonly VectorizationProvider IMPL = VectorizationProvider.GetInstance();
    private FlatVectorScorerUtil()
    {
    }

    /// <summary>
    /// Returns a FlatVectorsScorer that supports the Lucene99 format. Scorers retrieved through this
    /// method may be optimized on certain platforms. Otherwise, a DefaultFlatVectorScorer is returned.
    /// </summary>
    public static FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return IMPL.GetLucene99FlatVectorsScorer();
    }

    public static FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return IMPL.GetLucene99ScalarQuantizedVectorsScorer();
    }
}