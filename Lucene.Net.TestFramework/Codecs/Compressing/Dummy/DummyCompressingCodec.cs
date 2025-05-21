using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Codecs.Compressing;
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

namespace Org.Apache.Lucene.Tests.Codecs.Compressing.Dummy;
public class DummyCompressingCodec : CompressingCodec
{
    public static readonly CompressionMode DUMMY = new AnonymousCompressionMode();
    private sealed class AnonymousCompressionMode : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return DUMMY_COMPRESSOR;
        }

        public override Decompressor NewDecompressor()
        {
            return DUMMY_DECOMPRESSOR;
        }

        public override string ToString()
        {
            return "DUMMY";
        }
    }

    private static readonly Decompressor DUMMY_DECOMPRESSOR = new AnonymousDecompressor();
    private sealed class AnonymousDecompressor : Decompressor
    {
        public override void Decompress(Org.Apache.Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (!(offset + length <= originalLength))
                Debug.Fail("offset+length<=originalLength");
            if (bytes.bytes.Length < originalLength)
            {
                bytes.bytes = new byte[ArrayUtil.Oversize(originalLength, 1)];
            }

            @in.ReadBytes(bytes.bytes, 0, offset + length);
            bytes.offset = offset;
            bytes.length = length;
        }

        public override Decompressor Clone()
        {
            return this;
        }
    }

    private static readonly Compressor DUMMY_COMPRESSOR = new AnonymousCompressor();
    private sealed class AnonymousCompressor : Compressor
    {
        public override void Compress(ByteBuffersDataInput buffersInput, Org.Apache.Lucene.Store.DataOutput @out)
        {
            @out.CopyBytes(buffersInput, buffersInput.Length());
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public DummyCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("DummyCompressingStoredFieldsData", withSegmentSuffix ? "DummyCompressingStoredFields" : "", DUMMY, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public DummyCompressingCodec() : this(1 << 14, 128, false, 10)
    {
    }
}