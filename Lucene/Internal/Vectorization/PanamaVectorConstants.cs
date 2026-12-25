using Lucene.Util;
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

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Shared constants for implementations that take advantage of the Panama Vector API.
/// </summary>
internal sealed class PanamaVectorConstants
{
    /// <summary>
    /// Preferred width in bits for vectors.
    /// </summary>
    internal static readonly int PreferredVectorBitsize;
    /// <summary>
    /// Whether integer vectors can be trusted to actually be fast.
    /// </summary>
    internal static readonly bool EnableIntegerVectors;
    internal static readonly VectorSpecies<int> PrererredIntSpecies;
    internal static readonly VectorSpecies<double> PreferredDoubleSpecies;
    static PanamaVectorConstants()
    {
        // default to platform supported bitsize
        int vectorBitSize = VectorShape.PreferredShape().VectorBitSize();
        // but allow easy overriding for testing
        PreferredVectorBitsize = VectorizationProvider.TestsVectorSize.OrElse(vectorBitSize);
        // hotspot misses some SSE intrinsics, workaround it
        // to be fair, they do document this thing only works well with AVX2/AVX3 and Neon
        bool isAMD64withoutAVX2 = Constants.OsArch.Equals("amd64") && PreferredVectorBitsize < 256;
        EnableIntegerVectors = (isAMD64withoutAVX2 == false) || VectorizationProvider.TestsVectorSize.IsPresent();
        PrererredIntSpecies = VectorSpecies.Of(typeof(int), VectorShape.ForBitSize(PreferredVectorBitsize));
        PreferredDoubleSpecies = VectorSpecies.Of(typeof(double), VectorShape.ForBitSize(PreferredVectorBitsize));
    }

    private PanamaVectorConstants()
    {
    }
}
