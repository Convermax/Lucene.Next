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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Internal.Vectorization;
internal sealed class PanamaVectorConstants
{
    /// <summary>
    /// Preferred width in bits for vectors.
    /// </summary>
    internal static readonly int PREFERRED_VECTOR_BITSIZE;
    /// <summary>
    /// Whether integer vectors can be trusted to actually be fast.
    /// </summary>
    internal static readonly bool HAS_FAST_INTEGER_VECTORS;
    internal static readonly VectorSpecies<long> PRERERRED_LONG_SPECIES;
    internal static readonly VectorSpecies<int> PRERERRED_INT_SPECIES;
    static PanamaVectorConstants()
    {
        // default to platform supported bitsize
        int vectorBitSize = VectorShape.PreferredShape().VectorBitSize();
        // but allow easy overriding for testing
        PREFERRED_VECTOR_BITSIZE = VectorizationProvider.TESTS_VECTOR_SIZE.OrElse(vectorBitSize);
        // hotspot misses some SSE intrinsics, workaround it
        // to be fair, they do document this thing only works well with AVX2/AVX3 and Neon
        bool isAMD64withoutAVX2 = Constants.OS_ARCH.Equals("amd64") && PREFERRED_VECTOR_BITSIZE < 256;
        HAS_FAST_INTEGER_VECTORS = VectorizationProvider.TESTS_FORCE_INTEGER_VECTORS || (isAMD64withoutAVX2 == false);
        PRERERRED_LONG_SPECIES = VectorSpecies.Of(typeof(long), VectorShape.ForBitSize(PREFERRED_VECTOR_BITSIZE));
        PRERERRED_INT_SPECIES = VectorSpecies.Of(typeof(int), VectorShape.ForBitSize(PREFERRED_VECTOR_BITSIZE));
    }

    private PanamaVectorConstants()
    {
    }
}