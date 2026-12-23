using static Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsWriter;
using Lucene.Codecs;
using Lucene.Codecs.Compressing;
using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene90.Compressing;
public sealed class Lucene90CompressingStoredFieldsReader : StoredFieldsReader
{
    private static readonly int PREFETCH_CACHE_SIZE = 1 << 4;
    private static readonly int PREFETCH_CACHE_MASK = PREFETCH_CACHE_SIZE - 1;
    private readonly int version;
    private readonly FieldInfos fieldInfos;
    private readonly FieldsIndex indexReader;
    private readonly long maxPointer;
    private readonly IndexInput fieldsStream;
    private readonly int chunkSize;
    private readonly CompressionMode compressionMode;
    private readonly Decompressor decompressor;
    private readonly int numDocs;
    private readonly bool merging;
    private readonly BlockState state;
    // number of written blocks
    private readonly long numChunks;
    // number of incomplete compressed blocks written
    private readonly long numDirtyChunks;
    // cumulative number of docs in incomplete chunks
    private readonly long numDirtyDocs;
    // Cache of recently prefetched block IDs. This helps reduce chances of prefetching the same block
    // multiple times, which is otherwise likely due to index sorting or recursive graph bisection
    // clustering similar documents together. NOTE: this cache must be small since it's fully scanned.
    private readonly long[] prefetchedBlockIDCache;
    private int prefetchedBlockIDCacheIndex;
    private volatile bool closed;
    // what a merge needs to map the data file for itself
    private readonly Lucene.Store.Directory directory;
    private readonly string fieldsStreamFN;
    private readonly Lucene.Store.IOContext context;
    // the reader this one was cloned from, which owns the mapping merges read
    private readonly Lucene90CompressingStoredFieldsReader original;
    private IndexInput mergeFieldsStream;
    // merge instances handed out and not yet finished
    private int mergeInstances;
    // set once this merge instance has released the mapping
    private bool mergeFinished;

    // used by clone
    private Lucene90CompressingStoredFieldsReader(Lucene90CompressingStoredFieldsReader reader, bool merging, IndexInput fieldsStream)
    {
        this.version = reader.version;
        this.fieldInfos = reader.fieldInfos;
        this.fieldsStream = fieldsStream;
        this.directory = reader.directory;
        this.fieldsStreamFN = reader.fieldsStreamFN;
        this.context = reader.context;
        this.original = reader.original;
        this.indexReader = reader.indexReader.Clone();
        this.maxPointer = reader.maxPointer;
        this.chunkSize = reader.chunkSize;
        this.compressionMode = reader.compressionMode;
        this.decompressor = reader.decompressor.Clone();
        this.numDocs = reader.numDocs;
        this.numChunks = reader.numChunks;
        this.numDirtyChunks = reader.numDirtyChunks;
        this.numDirtyDocs = reader.numDirtyDocs;
        this.prefetchedBlockIDCache = new long[PREFETCH_CACHE_SIZE];
        DummyArrays.Fill(prefetchedBlockIDCache, -1);
        this.merging = merging;
        this.state = new BlockState(this);
        this.closed = false;
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90CompressingStoredFieldsReader(Lucene.Store.Directory d, Lucene.Index.SegmentInfo si, string segmentSuffix, FieldInfos fn, Lucene.Store.IOContext context, string formatName, CompressionMode compressionMode)
    {
        this.compressionMode = compressionMode;
        string segment = si.name;
        fieldInfos = fn;
        numDocs = si.MaxDoc();
        this.directory = d;
        this.context = context;
        this.original = this;

        this.fieldsStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, FIELDS_EXTENSION);
        Lucene.Store.ChecksumIndexInput metaIn = null;
        try
        {
            // Open the data file
            fieldsStream = d.OpenInput(fieldsStreamFN, context.WithHints(FileTypeHint.DATA, DataAccessHint.RANDOM, NoReuseHint.INSTANCE));
            version = CodecUtil.CheckIndexHeader(fieldsStream, formatName, VERSION_START, VERSION_CURRENT, si.GetId(), segmentSuffix);
            if (!(CodecUtil.IndexHeaderLength(formatName, segmentSuffix) == fieldsStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(formatName,segmentSuffix)==fieldsStream.GetFilePointer()");
            string metaStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, META_EXTENSION);
            metaIn = d.OpenChecksumInput(metaStreamFN);
            CodecUtil.CheckIndexHeader(metaIn, INDEX_CODEC_NAME + "Meta", META_VERSION_START, version, si.GetId(), segmentSuffix);
            chunkSize = metaIn.ReadVInt();
            decompressor = compressionMode.NewDecompressor();
            this.prefetchedBlockIDCache = new long[PREFETCH_CACHE_SIZE];
            DummyArrays.Fill(prefetchedBlockIDCache, -1);
            this.merging = false;
            this.state = new BlockState(this);
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(fieldsStream);
            long maxPointer = -1;
            FieldsIndex indexReader = null;
            FieldsIndexReader fieldsIndexReader = new FieldsIndexReader(d, si.name, segmentSuffix, INDEX_EXTENSION, INDEX_CODEC_NAME, si.GetId(), metaIn, context);
            indexReader = fieldsIndexReader;
            maxPointer = fieldsIndexReader.GetMaxPointer();
            this.maxPointer = maxPointer;
            this.indexReader = indexReader;
            numChunks = metaIn.ReadVLong();
            numDirtyChunks = metaIn.ReadVLong();
            numDirtyDocs = metaIn.ReadVLong();
            if (numChunks < numDirtyChunks)
            {
                throw new Lucene.Index.CorruptIndexException("Cannot have more dirty chunks than chunks: numChunks=" + numChunks + ", numDirtyChunks=" + numDirtyChunks, metaIn);
            }

            if ((numDirtyChunks == 0) != (numDirtyDocs == 0))
            {
                throw new Lucene.Index.CorruptIndexException("Cannot have dirty chunks without dirty docs or vice-versa: numDirtyChunks=" + numDirtyChunks + ", numDirtyDocs=" + numDirtyDocs, metaIn);
            }

            if (numDirtyDocs < numDirtyChunks)
            {
                throw new Lucene.Index.CorruptIndexException("Cannot have more dirty chunks than documents within dirty chunks: numDirtyChunks=" + numDirtyChunks + ", numDirtyDocs=" + numDirtyDocs, metaIn);
            }

            CodecUtil.CheckFooter(metaIn, null);
            metaIn.Dispose();
        }
        catch (Exception t)
        {
            try
            {
                if (metaIn != null)
                {
                    CodecUtil.CheckFooter(metaIn, t);
                    throw new InvalidOperationException("unreachable");
                }
                else
                {
                    throw;
                }
            }
            finally
            {
                IOUtils.CloseWhileSuppressingExceptions(t, this, metaIn);
            }
        }
    }

    /// <summary>
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if this FieldsReader is closed</exception>
    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this FieldsReader is closed");
        }
    }

    /// <summary>
    /// Close the underlying {@link IndexInput}s.
    /// </summary>
    public override void Dispose()
    {
        if (!closed)
        {
            IOUtils.Dispose(indexReader, fieldsStream, MergeFieldsStreamToClose());
            closed = true;
        }
    }

    /// <summary>
    /// The mapping a merge opened, read under the lock that guards it, closed outside it.
    /// </summary>
    private IndexInput MergeFieldsStreamToClose()
    {
        lock (this)
        {
            return original == this && mergeFieldsStream != fieldsStream ? mergeFieldsStream : null;
        }
    }

    internal static void ReadField(Lucene.Store.DataInput @in, StoredFieldVisitor visitor, FieldInfo info, int bits, Lucene.Store.DataInput source)
    {
        switch (bits & TYPE_MASK)
        {
            case BYTE_ARR:
                int length = @in.ReadVInt();
                visitor.BinaryField(info, new StoredFieldDataInput(@in, length));
                break;
            case STRING:
                visitor.StringField(info, @in.ReadString());
                break;
            case NUMERIC_INT:
                visitor.IntField(info, @in.ReadZInt());
                break;
            case NUMERIC_FLOAT:
                visitor.FloatField(info, ReadZFloat(@in));
                break;
            case NUMERIC_LONG:
                visitor.LongField(info, ReadTLong(@in));
                break;
            case NUMERIC_DOUBLE:
                visitor.DoubleField(info, ReadZDouble(@in));
                break;
            default:
                throw new Lucene.Index.CorruptIndexException("Unknown type flag: " + Integer.ToHexString(bits), source);
                break;
        }
    }

    internal static void SkipField(Lucene.Store.DataInput @in, int bits, Lucene.Store.DataInput source)
    {
        switch (bits & TYPE_MASK)
        {
            case BYTE_ARR:
            case STRING:
                int length = @in.ReadVInt();
                @in.SkipBytes(length);
                break;
            case NUMERIC_INT:
                @in.ReadZInt();
                break;
            case NUMERIC_FLOAT:
                ReadZFloat(@in);
                break;
            case NUMERIC_LONG:
                ReadTLong(@in);
                break;
            case NUMERIC_DOUBLE:
                ReadZDouble(@in);
                break;
            default:
                throw new Lucene.Index.CorruptIndexException("Unknown type flag: " + Integer.ToHexString(bits), source);
                break;
        }
    }

    /// <summary>
    /// Reads a float in a variable-length format. Reads between one and five bytes. Small integral
    /// values typically take fewer bytes.
    /// </summary>
    internal static float ReadZFloat(Lucene.Store.DataInput @in)
    {
        int b = @in.ReadByte() & 0xFF;
        if (b == 0xFF)
        {
            // negative value
            return FloatUtils.IntBitsToFloat(@in.ReadInt());
        }
        else if ((b & 0x80) != 0)
        {
            // small integer [-1..125]
            return (b & 0x7f) - 1;
        }
        else
        {
            // positive float
            int bits = b << 24 | ((@in.ReadShort() & 0xFFFF) << 8) | (@in.ReadByte() & 0xFF);
            return FloatUtils.IntBitsToFloat(bits);
        }
    }

    /// <summary>
    /// Reads a double in a variable-length format. Reads between one and nine bytes. Small integral
    /// values typically take fewer bytes.
    /// </summary>
    internal static double ReadZDouble(Lucene.Store.DataInput @in)
    {
        int b = @in.ReadByte() & 0xFF;
        if (b == 0xFF)
        {
            // negative value
            return BitConverter.Int64BitsToDouble(@in.ReadLong());
        }
        else if (b == 0xFE)
        {
            // float
            return FloatUtils.IntBitsToFloat(@in.ReadInt());
        }
        else if ((b & 0x80) != 0)
        {
            // small integer [-1..124]
            return (b & 0x7f) - 1;
        }
        else
        {
            // positive double
            long bits = ((long)(b)) << 56 | ((@in.ReadInt() & 0xFFFFFFFFL) << 24) | ((@in.ReadShort() & 0xFFFFL) << 8) | (@in.ReadByte() & 0xFFL);
            return BitConverter.Int64BitsToDouble(bits);
        }
    }

    /// <summary>
    /// Reads a long in a variable-length format. Reads between one andCorePropLo nine bytes. Small
    /// values typically take fewer bytes.
    /// </summary>
    internal static long ReadTLong(Lucene.Store.DataInput @in)
    {
        int header = @in.ReadByte() & 0xFF;
        long bits = header & 0x1F;
        if ((header & 0x20) != 0)
        {
            // continuation bit
            bits |= @in.ReadVLong() << 5;
        }

        long l = BitUtil.ZigZagDecode(bits);
        switch (header & DAY_ENCODING)
        {
            case SECOND_ENCODING:
                l *= SECOND;
                break;
            case HOUR_ENCODING:
                l *= HOUR;
                break;
            case DAY_ENCODING:
                l *= DAY;
                break;
            case 0:
                // uncompressed
                break;
            default:
                throw new InvalidOperationException();
                break;
        }

        return l;
    }

    /// <summary>
    /// A serialized document, you need to decode its input in order to get an actual {@link Document}.
    /// </summary>
    internal class SerializedDocument
    {
        // the serialized data
        internal readonly Lucene.Store.DataInput @in;
        // the number of bytes on which the document is encoded
        internal readonly int length;
        // the number of stored fields
        internal readonly int numStoredFields;
        internal SerializedDocument(Lucene.Store.DataInput @in, int length, int numStoredFields)
        {
            this.@in = @in;
            this.length = length;
            this.numStoredFields = numStoredFields;
        }
    }

    /// <summary>
    /// Keeps state about the current block of documents.
    /// </summary>
    private class BlockState
    {
        private int docBase, chunkDocs;
        // whether the block has been sliced, this happens for large documents
        private bool sliced;
        private long[] offsets = LongsRef.EMPTY_LONGS;
        private long[] numStoredFields = LongsRef.EMPTY_LONGS;
        // the start pointer at which you can read the compressed documents
        private long startPointer;
        private readonly BytesRef spare;
        private readonly BytesRef bytes;
        internal BlockState(Lucene90CompressingStoredFieldsReader pclass)
        {
            this.pclass = pclass;
            if (this.pclass.merging)
            {
                spare = new BytesRef();
                bytes = new BytesRef();
            }
            else
            {
                spare = bytes = null;
            }
        }

        internal virtual bool Contains(int docID)
        {
            return docID >= docBase && docID < docBase + chunkDocs;
        }

        /// <summary>
        /// Reset this block so that it stores state for the block that contains the given doc id.
        /// </summary>
        internal virtual void Reset(int docID)
        {
            try
            {
                DoReset(docID);
            }
            catch (Exception t)
            {
                // if the read failed, set chunkDocs to 0 so that it does not
                // contain any docs anymore and is not reused. This should help
                // get consistent exceptions when trying to get several
                // documents which are in the same corrupted block since it will
                // force the header to be decoded again
                chunkDocs = 0;
                throw;
            }
        }

        private void DoReset(int docID)
        {
            docBase = this.pclass.fieldsStream.ReadVInt();
            int token = this.pclass.fieldsStream.ReadVInt();
            chunkDocs = token >>> 2;
            if (Contains(docID) == false || docBase + chunkDocs > this.pclass.numDocs)
            {
                throw new Lucene.Index.CorruptIndexException("Corrupted: docID=" + docID + ", docBase=" + docBase + ", chunkDocs=" + chunkDocs + ", numDocs=" + this.pclass.numDocs, this.pclass.fieldsStream);
            }

            sliced = (token & 1) != 0;
            offsets = ArrayUtil.GrowNoCopy(offsets, chunkDocs + 1);
            numStoredFields = ArrayUtil.GrowNoCopy(numStoredFields, chunkDocs);
            if (chunkDocs == 1)
            {
                numStoredFields[0] = this.pclass.fieldsStream.ReadVInt();
                offsets[1] = this.pclass.fieldsStream.ReadVInt();
            }
            else
            {
                // Number of stored fields per document
                StoredFieldsInts.ReadInts(this.pclass.fieldsStream, chunkDocs, numStoredFields, 0);
                // The stream encodes the length of each document and we decode
                // it into a list of monotonically increasing offsets
                StoredFieldsInts.ReadInts(this.pclass.fieldsStream, chunkDocs, offsets, 1);
                for (int i = 0; i < chunkDocs; ++i)
                {
                    offsets[i + 1] += offsets[i];
                }

                // Additional validation: only the empty document has a serialized length of 0
                for (int i = 0; i < chunkDocs; ++i)
                {
                    long len = offsets[i + 1] - offsets[i];
                    long storedFields = numStoredFields[i];
                    if ((len == 0) != (storedFields == 0))
                    {
                        throw new Lucene.Index.CorruptIndexException("length=" + len + ", numStoredFields=" + storedFields, this.pclass.fieldsStream);
                    }
                }
            }

            startPointer = this.pclass.fieldsStream.GetFilePointer();
            if (this.pclass.merging)
            {
                int totalLength = checked((int)offsets[chunkDocs]);
                // decompress eagerly
                if (sliced)
                {
                    bytes.offset = bytes.length = 0;
                    for (int decompressed = 0; decompressed < totalLength;)
                    {
                        int toDecompress = Math.Min(totalLength - decompressed, this.pclass.chunkSize);
                        this.pclass.decompressor.Decompress(this.pclass.fieldsStream, toDecompress, 0, toDecompress, spare);
                        bytes.bytes = ArrayUtil.Grow(bytes.bytes, bytes.length + spare.length);
                        Array.Copy(spare.bytes, spare.offset, bytes.bytes, bytes.length, spare.length);
                        bytes.length += spare.length;
                        decompressed += toDecompress;
                    }
                }
                else
                {
                    this.pclass.decompressor.Decompress(this.pclass.fieldsStream, totalLength, 0, totalLength, bytes);
                }

                if (bytes.length != totalLength)
                {
                    throw new Lucene.Index.CorruptIndexException("Corrupted: expected chunk size = " + totalLength + ", got " + bytes.length, this.pclass.fieldsStream);
                }
            }
        }

        /// <summary>
        /// Get the serialized representation of the given docID. This docID has to be contained in the
        /// current block.
        /// </summary>
        internal virtual SerializedDocument Document(int docID)
        {
            if (Contains(docID) == false)
            {
                throw new ArgumentException();
            }

            int index = docID - docBase;
            int offset = checked((int)offsets[index]);
            int length = checked((int)offsets[index + 1]) - offset;
            int totalLength = checked((int)offsets[chunkDocs]);
            int numStoredFields = checked((int)this.numStoredFields[index]);
            BytesRef bytes;
            if (this.pclass.merging)
            {
                bytes = this.bytes;
            }
            else
            {
                bytes = new BytesRef();
            }

            Lucene.Store.DataInput documentInput;
            if (length == 0)
            {
                // empty
                documentInput = new ByteArrayDataInput();
            }
            else if (this.pclass.merging)
            {
                // already decompressed
                documentInput = new ByteArrayDataInput(bytes.bytes, bytes.offset + offset, length);
            }
            else if (sliced)
            {
                this.pclass.fieldsStream.Seek(startPointer);
                this.pclass.decompressor.Decompress(this.pclass.fieldsStream, this.pclass.chunkSize, offset, Math.Min(length, this.pclass.chunkSize - offset), bytes);
                documentInput = new AnonymousLuceneStoreDataInput(this, bytes, length);
            }
            else
            {
                this.pclass.fieldsStream.Seek(startPointer);
                this.pclass.decompressor.Decompress(this.pclass.fieldsStream, totalLength, offset, length, bytes);
                if (!(bytes.length == length))
                    throw new InvalidOperationException("bytes.length==length");
                documentInput = new ByteArrayDataInput(bytes.bytes, bytes.offset, bytes.length);
            }

            return new SerializedDocument(documentInput, length, numStoredFields);
        }

        private sealed class AnonymousLuceneStoreDataInput : Lucene.Store.DataInput
        {
            internal int decompressed;
            internal void FillBuffer()
            {
                if (!(decompressed <= length))
                    throw new InvalidOperationException("decompressed<=length");
                if (decompressed == length)
                {
                    throw new System.IO.EndOfStreamException();
                }

                int toDecompress = Math.Min(length - decompressed, this.pclass.pclass.chunkSize);
                this.pclass.pclass.decompressor.Decompress(this.pclass.pclass.fieldsStream, toDecompress, 0, toDecompress, bytes);
                decompressed += toDecompress;
            }

            public override byte ReadByte()
            {
                if (bytes.length == 0)
                {
                    FillBuffer();
                }

                --bytes.length;
                return bytes.bytes[bytes.offset++];
            }

            public override void ReadBytes(byte[] b, int offset, int len)
            {
                while (len > bytes.length)
                {
                    Array.Copy(bytes.bytes, bytes.offset, b, offset, bytes.length);
                    len -= bytes.length;
                    offset += bytes.length;
                    FillBuffer();
                }

                Array.Copy(bytes.bytes, bytes.offset, b, offset, len);
                bytes.offset += len;
                bytes.length -= len;
            }

            public override void SkipBytes(long numBytes)
            {
                if (numBytes < 0)
                {
                    throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
                }

                while (numBytes > bytes.length)
                {
                    numBytes -= bytes.length;
                    FillBuffer();
                }

                bytes.offset += (int) numBytes;
                bytes.length -= (int) numBytes;
            }

            private readonly BlockState pclass;
            private readonly int length;
            private readonly BytesRef bytes;

            public AnonymousLuceneStoreDataInput(BlockState pclass,BytesRef bytes, int length)
            {
                this.pclass = pclass;
                this.length = length;
                this.bytes = bytes;
                decompressed = bytes.length;
            }
        }

        private readonly Lucene90CompressingStoredFieldsReader pclass;
    }

    public override void Prefetch(int docID)
    {
        long blockID = indexReader.GetBlockID(docID);
        foreach (long prefetchedBlockID in prefetchedBlockIDCache)
        {
            if (prefetchedBlockID == blockID)
            {
                return;
            }
        }

        long blockStartPointer = indexReader.GetBlockStartPointer(blockID);
        long blockLength = indexReader.GetBlockLength(blockID);
        fieldsStream.Prefetch(blockStartPointer, blockLength);
        prefetchedBlockIDCache[prefetchedBlockIDCacheIndex++ & PREFETCH_CACHE_MASK] = blockID;
    }

    internal SerializedDocument DoSerializedDocument(int docID)
    {
        if (state.Contains(docID) == false)
        {
            fieldsStream.Seek(indexReader.GetStartPointer(docID));
            state.Reset(docID);
        }

        if (!(state.Contains(docID)))
            throw new InvalidOperationException("state.Contains(docID)");
        return state.Document(docID);
    }

    /// <summary>
    /// Checks if a given docID was loaded in the current block state.
    /// </summary>
    internal bool IsLoaded(int docID)
    {
        if (merging == false)
        {
            throw new InvalidOperationException("isLoaded should only ever get called on a merge instance");
        }

        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("isLoaded should only ever get called when the reader is on the current version");
        }

        return state.Contains(docID);
    }

    public override void Document(int docID, StoredFieldVisitor visitor)
    {
        SerializedDocument doc = DoSerializedDocument(docID);
        for (int fieldIDX = 0; fieldIDX < doc.numStoredFields; fieldIDX++)
        {
            long infoAndBits = doc.@in.ReadVLong();
            int fieldNumber = (int)((infoAndBits >>> TYPE_BITS));
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldNumber);
            if (fieldInfo == null)
            {
                throw new Lucene.Index.CorruptIndexException("Unknown field number: " + fieldNumber + ", docID=" + docID, fieldsStream);
            }

            int bits = (int)((infoAndBits & TYPE_MASK));
            switch (visitor.NeedsField(fieldInfo))
            {
                case StoredFieldVisitor.Status.YES:
                    ReadField(doc.@in, visitor, fieldInfo, bits, fieldsStream);
                    break;
                case StoredFieldVisitor.Status.NO:
                    if (fieldIDX == doc.numStoredFields - 1)
                    {
                        // don't skipField on last field value; treat like STOP
                        return;
                    }

                    SkipField(doc.@in, bits, fieldsStream);
                    break;
                case StoredFieldVisitor.Status.STOP:
                    return;
            }
        }
    }

    public override StoredFieldsReader Clone()
    {
        EnsureOpen();
        return new Lucene90CompressingStoredFieldsReader(this, false, fieldsStream.Clone());
    }

    public override StoredFieldsReader GetMergeInstance()
    {
        EnsureOpen();
        IndexInput stream = original.MergeFieldsStream();
        bool success = false;
        try
        {
            StoredFieldsReader mergeInstance = new Lucene90CompressingStoredFieldsReader(this, true, stream.Clone());
            success = true;
            return mergeInstance;
        }
        finally
        {
            if (success == false)
            {
                original.ReleaseMergeFieldsStream();
            }
        }
    }

    /// <summary>
    /// The data file as a merge reads it, front to back. Advice applies to a whole mapping, so a merge
    /// maps the file again. Mapped on the first merge, released by {@link #finishMerge()}.
    /// </summary>
    private IndexInput MergeFieldsStream()
    {
        lock (this)
        {
            if (!(original == this))
                throw new InvalidOperationException("original==this");
            EnsureOpen();
            if (mergeFieldsStream == null)
            {
                if (context.DoContext() == Lucene.Store.IOContext.Context.MERGE)
                {
                    // opened by a merge to begin with, so it already advises sequential reads
                    mergeFieldsStream = fieldsStream;
                }
                else
                {
                    try
                    {
                        mergeFieldsStream = directory.OpenInput(fieldsStreamFN, Lucene.Store.IOContext.Merge().WithHints(FileTypeHint.DATA, DataAccessHint.SEQUENTIAL, NoReuseHint.INSTANCE));
                    }
                    catch (FileNotFoundException _)
                    {
                        // an open reader outlives its files, so fall back to the mapping it already holds
                        mergeFieldsStream = fieldsStream;
                    }
                }
            }

            mergeInstances++;
            return mergeFieldsStream;
        }
    }

    /// <summary>
    /// Releases the mapping once no other merge instance holds it. A later merge maps it again.
    /// </summary>
    public override void FinishMerge()
    {
        if (merging == false || mergeFinished)
        {
            return;
        }

        mergeFinished = true;
        original.ReleaseMergeFieldsStream();
    }

    private void ReleaseMergeFieldsStream()
    {
        lock (this)
        {
            if (!(original == this))
                throw new InvalidOperationException("original==this");
            if (closed || mergeInstances == 0 || --mergeInstances > 0)
            {
                return;
            }

            if (mergeFieldsStream != null && mergeFieldsStream != fieldsStream)
            {
                mergeFieldsStream.Dispose();
            }

            mergeFieldsStream = null;
        }
    }

    internal int GetVersion()
    {
        return version;
    }

    internal CompressionMode GetCompressionMode()
    {
        return compressionMode;
    }

    internal FieldsIndex GetIndexReader()
    {
        return indexReader;
    }

    internal long GetMaxPointer()
    {
        return maxPointer;
    }

    internal IndexInput GetFieldsStream()
    {
        return fieldsStream;
    }

    internal int GetChunkSize()
    {
        return chunkSize;
    }

    internal long GetNumDirtyDocs()
    {
        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("getNumDirtyDocs should only ever get called when the reader is on the current version");
        }

        if (!(numDirtyDocs >= 0))
            throw new InvalidOperationException("numDirtyDocs>=0");
        return numDirtyDocs;
    }

    internal long GetNumDirtyChunks()
    {
        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("getNumDirtyChunks should only ever get called when the reader is on the current version");
        }

        if (!(numDirtyChunks >= 0))
            throw new InvalidOperationException("numDirtyChunks>=0");
        return numDirtyChunks;
    }

    internal long GetNumChunks()
    {
        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("getNumChunks should only ever get called when the reader is on the current version");
        }

        if (!(numChunks >= 0))
            throw new InvalidOperationException("numChunks>=0");
        return numChunks;
    }

    internal int GetNumDocs()
    {
        return numDocs;
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        indexReader.CheckIntegrity(merge);
        CodecUtil.ChecksumEntireFile(fieldsStream, merge);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(mode=" + compressionMode + ",chunksize=" + chunkSize + ")";
    }
}