using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Codecs.Lucene90.Compressing;
using Org.Apache.Lucene.Tests.Codecs.Compressing.Dummy;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Packed;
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
public abstract class CompressingCodec : FilterCodec
{
    /// <summary>
    /// Create a random instance.
    /// </summary>
    public static CompressingCodec RandomInstance(Random random, int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockShift)
    {
        switch (random.NextInt(6))
        {
            case 0:
                return new FastCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            case 1:
                return new FastDecompressionCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            case 2:
                return new HighCompressionCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            case 3:
                return new DummyCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            case 4:
                return new DeflateWithPresetCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            case 5:
                return new LZ4WithPresetCompressingCodec(chunkSize, maxDocsPerChunk, withSegmentSuffix, blockShift);
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    /// <summary>
    /// Creates a random {@link CompressingCodec} that is using an empty segment suffix
    /// </summary>
    public static CompressingCodec RandomInstance(Random random)
    {
        int chunkSize = random.NextBoolean() ? RandomNumbers.RandomIntBetween(random, 10, 100) : RandomNumbers.RandomIntBetween(random, 10, 1 << 15);
        int chunkDocs = random.NextBoolean() ? RandomNumbers.RandomIntBetween(random, 1, 10) : RandomNumbers.RandomIntBetween(random, 64, 1024);
        int blockSize = random.NextBoolean() ? RandomNumbers.RandomIntBetween(random, DirectMonotonicWriter.MIN_BLOCK_SHIFT, 10) : RandomNumbers.RandomIntBetween(random, DirectMonotonicWriter.MIN_BLOCK_SHIFT, DirectMonotonicWriter.MAX_BLOCK_SHIFT);
        return RandomInstance(random, chunkSize, chunkDocs, false, blockSize);
    }

    /// <summary>
    /// Creates a random {@link CompressingCodec} with more reasonable parameters for big tests.
    /// </summary>
    public static CompressingCodec ReasonableInstance(Random random)
    {
        // e.g. defaults use 2^14 for FAST and ~ 2^16 for HIGH
        int chunkSize = TestUtil.NextInt(random, 1 << 13, 1 << 17);
        // e.g. defaults use 128 for FAST and 512 for HIGH
        int chunkDocs = TestUtil.NextInt(random, 1 << 6, 1 << 10);
        // e.g. defaults use 1024 for both cases
        int blockShift = TestUtil.NextInt(random, 8, 12);
        return RandomInstance(random, chunkSize, chunkDocs, false, blockShift);
    }

    /// <summary>
    /// Creates a random {@link CompressingCodec} that is using a segment suffix
    /// </summary>
    public static CompressingCodec RandomInstance(Random random, bool withSegmentSuffix)
    {
        return RandomInstance(random, RandomNumbers.RandomIntBetween(random, 1, 1 << 15), RandomNumbers.RandomIntBetween(random, 64, 1024), withSegmentSuffix, RandomNumbers.RandomIntBetween(random, 1, 1024));
    }

    private readonly Lucene90CompressingStoredFieldsFormat storedFieldsFormat;
    private readonly Lucene90CompressingTermVectorsFormat termVectorsFormat;
    /// <summary>
    /// Creates a compressing codec with a given segment suffix
    /// </summary>
    public CompressingCodec(string name, string segmentSuffix, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift) : base(name, TestUtil.GetDefaultCodec())
    {
        this.storedFieldsFormat = new Lucene90CompressingStoredFieldsFormat(name, segmentSuffix, compressionMode, chunkSize, maxDocsPerChunk, blockShift);
        this.termVectorsFormat = new Lucene90CompressingTermVectorsFormat(name, segmentSuffix, compressionMode, chunkSize, maxDocsPerChunk, blockShift);
    }

    /// <summary>
    /// Creates a compressing codec with an empty segment suffix
    /// </summary>
    public CompressingCodec(string name, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockSize) : this(name, "", compressionMode, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return storedFieldsFormat;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return termVectorsFormat;
    }

    public override string ToString()
    {
        return GetName() + "(storedFieldsFormat=" + storedFieldsFormat + ", termVectorsFormat=" + termVectorsFormat + ")";
    }
}