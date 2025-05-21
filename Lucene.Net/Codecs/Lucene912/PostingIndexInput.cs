using Org.Apache.Lucene.Internal.Vectorization;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
public sealed class PostingIndexInput
{
    private static readonly VectorizationProvider VECTORIZATION_PROVIDER = VectorizationProvider.GetInstance();
    public readonly ForUtil forUtil;
    public readonly ForDeltaUtil forDeltaUtil;
    private readonly PostingDecodingUtil postingDecodingUtil;
    public PostingIndexInput(IndexInput @in, ForUtil forUtil, ForDeltaUtil forDeltaUtil)
    {
        this.forUtil = forUtil;
        this.forDeltaUtil = forDeltaUtil;
        this.postingDecodingUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
    }

    /// <summary>
    /// Decode 128 integers stored on {@code bitsPerValues} bits per value into {@code longs}.
    /// </summary>
    public void Decode(int bitsPerValue, long[] longs)
    {
        forUtil.Decode(bitsPerValue, postingDecodingUtil, longs);
    }

    /// <summary>
    /// Decode 128 integers stored on {@code bitsPerValues} bits per value, compute their prefix sum,
    /// and store results into {@code longs}.
    /// </summary>
    public void DecodeAndPrefixSum(int bitsPerValue, long @base, long[] longs)
    {
        forDeltaUtil.DecodeAndPrefixSum(bitsPerValue, postingDecodingUtil, @base, longs);
    }
}