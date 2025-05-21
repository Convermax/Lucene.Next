using Org.Apache.Lucene.Codecs.Lucene90;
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
public class DeflateWithPresetCompressingCodec : CompressingCodec
{
    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public DeflateWithPresetCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("DeflateWithPresetCompressingStoredFieldsData", withSegmentSuffix ? "DeflateWithPresetCompressingStoredFields" : "", new DeflateWithPresetDictCompressionMode(), chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// No-arg constructor.
    /// </summary>
    public DeflateWithPresetCompressingCodec() : this(1 << 18, 512, false, 10)
    {
    }
}