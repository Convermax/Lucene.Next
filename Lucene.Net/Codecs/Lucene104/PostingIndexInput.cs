using Lucene.Internal.Vectorization;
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

namespace Lucene.Codecs.Lucene104;
public sealed class PostingIndexInput
{
    private static readonly VectorizationProvider VECTORIZATION_PROVIDER = VectorizationProvider.GetInstance();
    public readonly ForUtil forUtil;
    private readonly PostingDecodingUtil postingDecodingUtil;
    public PostingIndexInput(IndexInput @in, ForUtil forUtil)
    {
        this.forUtil = forUtil;
        this.postingDecodingUtil = VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
    }

    /// <summary>
    /// Decode 256 integers stored on {@code bitsPerValues} bits per value into {@code ints}.
    /// </summary>
    public void Decode(int bitsPerValue, int[] ints)
    {
        forUtil.Decode(bitsPerValue, postingDecodingUtil, ints);
    }
}