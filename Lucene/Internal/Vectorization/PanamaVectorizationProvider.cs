using Lucene.Codecs.Hnsw;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Internal.Vectorization;

internal sealed class PanamaVectorizationProvider : VectorizationProvider
{
    private readonly VectorUtilSupport vectorUtilSupport;
    internal PanamaVectorizationProvider()
    {
        // hack to work around for JDK-8309727:
        FloatVector.FromArray(FloatVector.SPECIES_PREFERRED, new float[FloatVector.SPECIES_PREFERRED.Length], 0);
        if (PanamaVectorConstants.PREFERRED_VECTOR_BITSIZE < 128)
        {
            throw new NotSupportedException("Vector bit size is less than 128: " + PanamaVectorConstants.PREFERRED_VECTOR_BITSIZE);
        }

        if (PanamaVectorConstants.ENABLE_INTEGER_VECTORS == false)
        {
            throw new NotSupportedException("CPU type or flags do not guarantee support for fast integer vectorization");
        }

        this.vectorUtilSupport = new PanamaVectorUtilSupport();
        LogIncubatorSetup();
    }

    [SuppressForbidden(reason: "We log at info level here, it's fine.")]
    private void LogIncubatorSetup()
    {
        var log = Logger.GetLogger(GetType().GetName());
        log.Info(String.Format(Locale.ENGLISH, "Java vector incubator API enabled; uses preferredBitSize={0}{1}{2}", PanamaVectorConstants.PREFERRED_VECTOR_BITSIZE, Constants.HAS_FAST_VECTOR_FMA ? "; FMA enabled" : "", VectorizationProvider.TESTS_VECTOR_SIZE.IsPresent() ? "; testMode enabled" : ""));
    }

    public override VectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return Lucene99MemorySegmentFlatVectorsScorer.INSTANCE;
    }

    public override FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return Lucene99MemorySegmentScalarQuantizedVectorScorer.INSTANCE;
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        if (input is MemorySegmentAccessInput msai)
        {
            MemorySegment ms = msai.SegmentSliceOrNull(0, input.Length());
            if (ms != null)
            {
                return new MemorySegmentPostingDecodingUtil(input, ms);
            }
        }

        return new PostingDecodingUtil(input);
    }

    public override DocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return PanamaDocValuesRangeSupport.INSTANCE;
    }

    public override DocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return PanamaDocValuesBulkDecodeSupport.INSTANCE;
    }
}
