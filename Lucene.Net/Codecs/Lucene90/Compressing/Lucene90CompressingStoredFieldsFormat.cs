using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
public class Lucene90CompressingStoredFieldsFormat : StoredFieldsFormat
{
    private readonly string formatName;
    private readonly string segmentSuffix;
    private readonly CompressionMode compressionMode;
    private readonly int chunkSize;
    private readonly int maxDocsPerChunk;
    private readonly int blockShift;
    /// <summary>
    /// Create a new {@link Lucene90CompressingStoredFieldsFormat} with an empty segment suffix.
    /// </summary>
    /// <remarks>
    /// @seeLucene90CompressingStoredFieldsFormat#Lucene90CompressingStoredFieldsFormat(String,
    ///     String, CompressionMode, int, int, int)
    /// </remarks>
    public Lucene90CompressingStoredFieldsFormat(string formatName, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift) : this(formatName, "", compressionMode, chunkSize, maxDocsPerChunk, blockShift)
    {
    }

    /// <summary>
    /// Create a new {@link Lucene90CompressingStoredFieldsFormat}.
    /// 
    /// <p><code>formatName</code> is the name of the format. This name will be used in the file
    /// formats to perform {@link CodecUtil#checkIndexHeader codec header checks}.
    /// 
    /// <p><code>segmentSuffix</code> is the segment suffix. This suffix is added to the result file
    /// name only if it's not the empty string.
    /// 
    /// <p>The <code>compressionMode</code> parameter allows you to choose between compression
    /// algorithms that have various compression and decompression speeds so that you can pick the one
    /// that best fits your indexing and searching throughput. You should never instantiate two {@link
    /// Lucene90CompressingStoredFieldsFormat}s that have the same name but different {@link
    /// CompressionMode}s.
    /// 
    /// <p><code>chunkSize</code> is the minimum byte size of a chunk of documents. A value of <code>1
    /// </code> can make sense if there is redundancy across fields. <code>maxDocsPerChunk</code> is an
    /// upperbound on how many docs may be stored in a single chunk. This is to bound the cpu costs for
    /// highly compressible data.
    /// 
    /// <p>Higher values of <code>chunkSize</code> should improve the compression ratio but will
    /// require more memory at indexing time and might make document loading a little slower (depending
    /// on the size of your OS cache compared to the size of your index).
    /// </summary>
    /// <param name = "formatName">the name of the {@link StoredFieldsFormat}</param>
    /// <param name = "compressionMode">the {@link CompressionMode} to use</param>
    /// <param name = "chunkSize">the minimum number of bytes of a single chunk of stored documents</param>
    /// <param name = "maxDocsPerChunk">the maximum number of documents in a single chunk</param>
    /// <param name = "blockShift">the log in base 2 of number of chunks to store in an index block</param>
    /// <remarks>@seeCompressionMode</remarks>
    public Lucene90CompressingStoredFieldsFormat(string formatName, string segmentSuffix, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift)
    {
        this.formatName = formatName;
        this.segmentSuffix = segmentSuffix;
        this.compressionMode = compressionMode;
        if (chunkSize < 1)
        {
            throw new ArgumentException("chunkSize must be >= 1");
        }

        this.chunkSize = chunkSize;
        if (maxDocsPerChunk < 1)
        {
            throw new ArgumentException("maxDocsPerChunk must be >= 1");
        }

        this.maxDocsPerChunk = maxDocsPerChunk;
        if (blockShift < DirectMonotonicWriter.MIN_BLOCK_SHIFT || blockShift > DirectMonotonicWriter.MAX_BLOCK_SHIFT)
        {
            throw new ArgumentException("blockSize must be in " + DirectMonotonicWriter.MIN_BLOCK_SHIFT + "-" + DirectMonotonicWriter.MAX_BLOCK_SHIFT + ", got " + blockShift);
        }

        this.blockShift = blockShift;
    }

    public override StoredFieldsReader FieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context)
    {
        return new Lucene90CompressingStoredFieldsReader(directory, si, segmentSuffix, fn, context, formatName, compressionMode);
    }

    public override StoredFieldsWriter FieldsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        return new Lucene90CompressingStoredFieldsWriter(directory, si, segmentSuffix, context, formatName, compressionMode, chunkSize, maxDocsPerChunk, blockShift);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(compressionMode=" + compressionMode + ", chunkSize=" + chunkSize + ", maxDocsPerChunk=" + maxDocsPerChunk + ", blockShift=" + blockShift + ")";
    }
}