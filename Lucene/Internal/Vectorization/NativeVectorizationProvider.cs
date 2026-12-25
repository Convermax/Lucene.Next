using Lucene.Codecs.Hnsw;
using Lucene.Store;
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
/// Native provider returning native implementations which delegates to Panama implementation.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class NativeVectorizationProvider : VectorizationProvider
{
    private readonly VectorizationProvider delegateVectorUtilProvider = new PanamaVectorizationProvider();
    private readonly IVectorUtilSupport vectorUtilSupport;
    internal NativeVectorizationProvider()
    {
        vectorUtilSupport = new NativeVectorUtilSupport(delegateVectorUtilProvider.GetVectorUtilSupport());
        LogIncubatorSetup();
    }

    [SuppressForbidden(reason: "We log at info level here, it's fine.")]
    private void LogIncubatorSetup()
    {
        var log = Logger.GetLogger(GetType().GetName());
        log.Info(String.Format(Locale.ENGLISH, "Native vectorization enabled; uses preferredBitSize={0}{1}{2}; strict mode={3}; native library loaded={4};", PanamaVectorConstants.PREFERRED_VECTOR_BITSIZE, Constants.HAS_FAST_VECTOR_FMA ? "; FMA enabled" : "", VectorizationProvider.TESTS_VECTOR_SIZE.IsPresent() ? "; testMode enabled" : "", Constants.NATIVE_STRICT_MODE ? "true" : "false", NativeVectorUtilSupport.IsLibraryLoaded() ? "true, using " + GetType().GetSimpleName() : "false, switching to " + delegateVectorUtilProvider.GetType().GetSimpleName() + "as fallback"));
    }

    public override IVectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override IFlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return delegateVectorUtilProvider.GetLucene99FlatVectorsScorer();
    }

    public override IFlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return delegateVectorUtilProvider.GetLucene99ScalarQuantizedVectorsScorer();
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return delegateVectorUtilProvider.NewPostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return delegateVectorUtilProvider.GetDocValuesRangeSupport();
    }

    public override IDocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return delegateVectorUtilProvider.GetDocValuesBulkDecodeSupport();
    }
}
