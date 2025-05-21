using Org.Apache.Lucene.Codecs.Compressing;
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

namespace Org.Apache.Lucene.Tests.Codecs.Compressing;
public class FastDecompressionCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public FastDecompressionCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("FastDecompressionCompressingStoredFieldsData", withSegmentSuffix ? "FastDecompressionCompressingStoredFields" : "", CompressionMode.FAST_DECOMPRESSION, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public FastDecompressionCompressingCodec() : this(1 << 14, 256, false, 10)
    {
    }
}