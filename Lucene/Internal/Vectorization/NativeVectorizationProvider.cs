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
        vectorUtilSupport = new NativeVectorUtilSupport(delegateVectorUtilProvider.VectorUtilSupport);
        LogIncubatorSetup();
    }

    [SuppressForbidden(reason: "We log at info level here, it's fine.")]
    private void LogIncubatorSetup()
    {
        var log = Logger.GetLogger(GetType().GetName());
        log.Info(String.Format(Locale.English, "Native vectorization enabled; uses preferredBitSize={0}{1}{2}; strict mode={3}; native library loaded={4};", PanamaVectorConstants.PreferredVectorBitsize, Constants.HasFastVectorFma ? "; FMA enabled" : "", VectorizationProvider.TestsVectorSize.IsPresent() ? "; testMode enabled" : "", Constants.NativeStrictMode ? "true" : "false", NativeVectorUtilSupport.IsLibraryLoaded ? "true, using " + GetType().GetSimpleName() : "false, switching to " + delegateVectorUtilProvider.GetType().GetSimpleName() + "as fallback"));
    }

    public override IVectorUtilSupport VectorUtilSupport => vectorUtilSupport;

    public override IFlatVectorsScorer Lucene99FlatVectorsScorer => delegateVectorUtilProvider.Lucene99FlatVectorsScorer;

    public override IFlatVectorsScorer Lucene99ScalarQuantizedVectorsScorer => delegateVectorUtilProvider.Lucene99ScalarQuantizedVectorsScorer;

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return delegateVectorUtilProvider.NewPostingDecodingUtil(input);
    }

    public override IDocValuesRangeSupport DocValuesRangeSupport => delegateVectorUtilProvider.DocValuesRangeSupport;

    public override IDocValuesBulkDecodeSupport DocValuesBulkDecodeSupport => delegateVectorUtilProvider.DocValuesBulkDecodeSupport;
}
