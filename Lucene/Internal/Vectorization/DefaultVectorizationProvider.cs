using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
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

namespace Lucene.Internal.Vectorization;
internal sealed class DefaultVectorizationProvider : VectorizationProvider
{
    private readonly VectorUtilSupport vectorUtilSupport;
    internal DefaultVectorizationProvider()
    {
        vectorUtilSupport = new DefaultVectorUtilSupport();
    }

    public override VectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return DefaultFlatVectorScorer.INSTANCE;
    }

    public override FlatVectorsScorer GetLucene99ScalarQuantizedVectorsScorer()
    {
        return new Lucene99ScalarQuantizedVectorScorer(DefaultFlatVectorScorer.INSTANCE);
    }

    public override PostingDecodingUtil NewPostingDecodingUtil(IndexInput input)
    {
        return new PostingDecodingUtil(input);
    }

    public override DocValuesRangeSupport GetDocValuesRangeSupport()
    {
        return DefaultDocValuesRangeSupport.INSTANCE;
    }

    public override DocValuesBulkDecodeSupport GetDocValuesBulkDecodeSupport()
    {
        return DefaultDocValuesBulkDecodeSupport.INSTANCE;
    }
}