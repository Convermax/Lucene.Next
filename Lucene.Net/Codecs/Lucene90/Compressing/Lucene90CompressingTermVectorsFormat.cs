using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
public class Lucene90CompressingTermVectorsFormat : TermVectorsFormat
{
    private readonly string formatName;
    private readonly string segmentSuffix;
    private readonly CompressionMode compressionMode;
    private readonly int chunkSize;
    private readonly int blockSize;
    private readonly int maxDocsPerChunk;
    /// <summary>
    /// Create a new {@link Lucene90CompressingTermVectorsFormat}.
    /// 
    /// <p><code>formatName</code> is the name of the format. This name will be used in the file
    /// formats to perform {@link CodecUtil#checkIndexHeader codec header checks}.
    /// 
    /// <p>The <code>compressionMode</code> parameter allows you to choose between compression
    /// algorithms that have various compression and decompression speeds so that you can pick the one
    /// that best fits your indexing and searching throughput. You should never instantiate two {@link
    /// Lucene90CompressingTermVectorsFormat}s that have the same name but different {@link
    /// CompressionMode}s.
    /// 
    /// <p><code>chunkSize</code> is the minimum byte size of a chunk of documents. Higher values of
    /// <code>chunkSize</code> should improve the compression ratio but will require more memory at
    /// indexing time and might make document loading a little slower (depending on the size of your OS
    /// cache compared to the size of your index).
    /// </summary>
    /// <param name = "formatName">the name of the {@link StoredFieldsFormat}</param>
    /// <param name = "segmentSuffix">a suffix to append to files created by this format</param>
    /// <param name = "compressionMode">the {@link CompressionMode} to use</param>
    /// <param name = "chunkSize">the minimum number of bytes of a single chunk of stored documents</param>
    /// <param name = "maxDocsPerChunk">the maximum number of documents in a single chunk</param>
    /// <param name = "blockSize">the number of chunks to store in an index block.</param>
    /// <remarks>@seeCompressionMode</remarks>
    public Lucene90CompressingTermVectorsFormat(string formatName, string segmentSuffix, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockSize)
    {
        this.formatName = formatName;
        this.segmentSuffix = segmentSuffix;
        this.compressionMode = compressionMode;
        if (chunkSize < 1)
        {
            throw new ArgumentException("chunkSize must be >= 1");
        }

        this.chunkSize = chunkSize;
        this.maxDocsPerChunk = maxDocsPerChunk;
        if (blockSize < 1)
        {
            throw new ArgumentException("blockSize must be >= 1");
        }

        this.blockSize = blockSize;
    }

    public override TermVectorsReader VectorsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Org.Apache.Lucene.Store.IOContext context)
    {
        return new Lucene90CompressingTermVectorsReader(directory, segmentInfo, segmentSuffix, fieldInfos, context, formatName, compressionMode);
    }

    public override TermVectorsWriter VectorsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, Org.Apache.Lucene.Store.IOContext context)
    {
        return new Lucene90CompressingTermVectorsWriter(directory, segmentInfo, segmentSuffix, context, formatName, compressionMode, chunkSize, maxDocsPerChunk, blockSize);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(compressionMode=" + compressionMode + ", chunkSize=" + chunkSize + ", maxDocsPerChunk=" + maxDocsPerChunk + ", blockSize=" + blockSize + ")";
    }
}