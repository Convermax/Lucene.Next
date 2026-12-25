using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsWriter;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// <see cref="Lucene.Codecs.StoredFieldsReader"/> impl for <see cref="Lucene90CompressingStoredFieldsFormat"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene90CompressingStoredFieldsReader : StoredFieldsReader
{
    private static readonly int PrefetchCacheSize = 1 << 4;
    private static readonly int PrefetchCacheMask = PrefetchCacheSize - 1;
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
    // to open the data file again for merge instances
    private readonly Directory directory;
    private readonly string fieldsStreamFN;
    private readonly IOContext dataContext;
    // the reader this one was cloned from
    private readonly Lucene90CompressingStoredFieldsReader original;
    // the input for merges and other sequential reads, opened lazily and closed with this reader
    private IndexInput mergeInstanceFieldsStream;

    // used by clone
    private Lucene90CompressingStoredFieldsReader(Lucene90CompressingStoredFieldsReader reader, bool merging, IndexInput fieldsStream)
    {
        this.version = reader.version;
        this.fieldInfos = reader.fieldInfos;
        this.fieldsStream = fieldsStream;
        this.directory = reader.directory;
        this.fieldsStreamFN = reader.fieldsStreamFN;
        this.dataContext = reader.dataContext;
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
        this.prefetchedBlockIDCache = new long[PrefetchCacheSize];
        Arrays.Fill(prefetchedBlockIDCache, -1);
        this.merging = merging;
        this.state = new BlockState(this);
        this.closed = false;
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90CompressingStoredFieldsReader(Directory d, SegmentInfo si, string segmentSuffix, FieldInfos fn, IOContext context, string formatName, CompressionMode compressionMode)
    {
        this.compressionMode = compressionMode;
        string segment = si.name;
        fieldInfos = fn;
        numDocs = si.MaxDoc();
        this.directory = d;
        this.dataContext = context.OverrideHints(FileTypeHint.Data, DataAccessHint.Random, NoReuseHint.Instance);
        this.original = this;

        this.fieldsStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, FieldsExtension);
        ChecksumIndexInput metaIn = null;
        try
        {
            // Open the data file
            fieldsStream = d.OpenInput(fieldsStreamFN, dataContext);
            version = CodecUtil.CheckIndexHeader(fieldsStream, formatName, VersionStart, VersionCurrent, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(formatName, segmentSuffix) == fieldsStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(formatName,segmentSuffix)==fieldsStream.GetFilePointer()");
            string metaStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, MetaExtension);
            metaIn = d.OpenChecksumInput(metaStreamFN);
            CodecUtil.CheckIndexHeader(metaIn, IndexCodecName + "Meta", MetaVersionStart, version, si.GetId(), segmentSuffix);
            chunkSize = metaIn.ReadVInt();
            decompressor = compressionMode.NewDecompressor();
            this.prefetchedBlockIDCache = new long[PrefetchCacheSize];
            Arrays.Fill(prefetchedBlockIDCache, -1);
            this.merging = false;
            this.state = new BlockState(this);
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FooterMagic + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(fieldsStream);
            long maxPointer = -1;
            FieldsIndex indexReader = null;
            FieldsIndexReader fieldsIndexReader = new FieldsIndexReader(d, si.name, segmentSuffix, IndexExtension, IndexCodecName, si.GetId(), metaIn, context);
            indexReader = fieldsIndexReader;
            maxPointer = fieldsIndexReader.GetMaxPointer();
            this.maxPointer = maxPointer;
            this.indexReader = indexReader;
            numChunks = metaIn.ReadVLong();
            numDirtyChunks = metaIn.ReadVLong();
            numDirtyDocs = metaIn.ReadVLong();
            if (numChunks < numDirtyChunks)
            {
                throw new CorruptIndexException("Cannot have more dirty chunks than chunks: numChunks=" + numChunks + ", numDirtyChunks=" + numDirtyChunks, metaIn);
            }

            if ((numDirtyChunks == 0) != (numDirtyDocs == 0))
            {
                throw new CorruptIndexException("Cannot have dirty chunks without dirty docs or vice-versa: numDirtyChunks=" + numDirtyChunks + ", numDirtyDocs=" + numDirtyDocs, metaIn);
            }

            if (numDirtyDocs < numDirtyChunks)
            {
                throw new CorruptIndexException("Cannot have more dirty chunks than documents within dirty chunks: numDirtyChunks=" + numDirtyChunks + ", numDirtyDocs=" + numDirtyDocs, metaIn);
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

    /// <exception cref="ObjectDisposedException">if this FieldsReader is closed</exception>
    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this FieldsReader is closed");
        }
    }

    /// <summary>
    /// Close the underlying <see cref="IndexInput"/>s.
    /// </summary>
    public override void Dispose()
    {
        IndexInput merge;
        lock (this)
        {
            if (closed)
            {
                return;
            }

            closed = true;
            merge = original == this && mergeInstanceFieldsStream != fieldsStream ? mergeInstanceFieldsStream : null;
            mergeInstanceFieldsStream = null;
        }

        IOUtils.Dispose(indexReader, fieldsStream, merge);
    }

    internal static void ReadField(DataInput @in, StoredFieldVisitor visitor, FieldInfo info, int bits, DataInput source)
    {
        switch (bits & TypeMask)
        {
            case ByteArr:
                int length = @in.ReadVInt();
                visitor.BinaryField(info, new StoredFieldDataInput(@in, length));
                break;
            case Lucene90CompressingStoredFieldsWriter.String:
                visitor.StringField(info, @in.ReadString());
                break;
            case NumericInt:
                visitor.IntField(info, @in.ReadZInt());
                break;
            case NumericFloat:
                visitor.FloatField(info, ReadZFloat(@in));
                break;
            case NumericLong:
                visitor.LongField(info, ReadTLong(@in));
                break;
            case NumericDouble:
                visitor.DoubleField(info, ReadZDouble(@in));
                break;
            default:
                throw new CorruptIndexException("Unknown type flag: " + Integer.ToHexString(bits), source);
        }
    }

    internal static void SkipField(DataInput @in, int bits, DataInput source)
    {
        switch (bits & TypeMask)
        {
            case ByteArr:
            case Lucene90CompressingStoredFieldsWriter.String:
                int length = @in.ReadVInt();
                @in.SkipBytes(length);
                break;
            case NumericInt:
                @in.ReadZInt();
                break;
            case NumericFloat:
                ReadZFloat(@in);
                break;
            case NumericLong:
                ReadTLong(@in);
                break;
            case NumericDouble:
                ReadZDouble(@in);
                break;
            default:
                throw new CorruptIndexException("Unknown type flag: " + Integer.ToHexString(bits), source);
        }
    }

    /// <summary>
    /// Reads a float in a variable-length format. Reads between one and five bytes. Small integral
    /// values typically take fewer bytes.
    /// </summary>
    internal static float ReadZFloat(DataInput @in)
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
    internal static double ReadZDouble(DataInput @in)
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
            long bits = ((long)b) << 56 | ((@in.ReadInt() & 0xFFFFFFFFL) << 24) | ((@in.ReadShort() & 0xFFFFL) << 8) | (@in.ReadByte() & 0xFFL);
            return BitConverter.Int64BitsToDouble(bits);
        }
    }

    /// <summary>
    /// Reads a long in a variable-length format. Reads between one andCorePropLo nine bytes. Small
    /// values typically take fewer bytes.
    /// </summary>
    internal static long ReadTLong(DataInput @in)
    {
        int header = @in.ReadByte() & 0xFF;
        long bits = header & 0x1F;
        if ((header & 0x20) != 0)
        {
            // continuation bit
            bits |= @in.ReadVLong() << 5;
        }

        long l = BitUtil.ZigZagDecode(bits);
        switch (header & DayEncoding)
        {
            case SecondEncoding:
                l *= Second;
                break;
            case HourEncoding:
                l *= Hour;
                break;
            case DayEncoding:
                l *= Day;
                break;
            case 0:
                // uncompressed
                break;
            default:
                throw new InvalidOperationException();
        }

        return l;
    }

    /// <summary>
    /// A serialized document, you need to decode its input in order to get an actual <see cref="Lucene.Documents.Document"/>.
    /// </summary>
    internal class SerializedDocument
    {
        // the serialized data
        internal readonly DataInput @in;
        // the number of bytes on which the document is encoded
        internal readonly int length;
        // the number of stored fields
        internal readonly int numStoredFields;
        internal SerializedDocument(DataInput @in, int length, int numStoredFields)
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
        private long[] offsets = LongsRef.EmptyLongs;
        private long[] numStoredFields = LongsRef.EmptyLongs;
        // the start pointer at which you can read the compressed documents
        private long startPointer;
        // whether the preset dictionary has been decompressed and can be reused
        private bool dictDecompressed;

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
            catch (Exception)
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
            dictDecompressed = false;
            docBase = this.pclass.fieldsStream.ReadVInt();
            int token = this.pclass.fieldsStream.ReadVInt();
            chunkDocs = token >>> 2;
            if (Contains(docID) == false || docBase + chunkDocs > this.pclass.numDocs)
            {
                throw new CorruptIndexException("Corrupted: docID=" + docID + ", docBase=" + docBase + ", chunkDocs=" + chunkDocs + ", numDocs=" + this.pclass.numDocs, this.pclass.fieldsStream);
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
                        throw new CorruptIndexException("length=" + len + ", numStoredFields=" + storedFields, this.pclass.fieldsStream);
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
                    throw new CorruptIndexException("Corrupted: expected chunk size = " + totalLength + ", got " + bytes.length, this.pclass.fieldsStream);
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

            DataInput documentInput;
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
                documentInput = new AnonymousDataInput(this, bytes, length);
            }
            else
            {
                this.pclass.fieldsStream.Seek(startPointer);
                bool reuseIfPossible = dictDecompressed;
                // clear first so a failed decompression cannot leave stale reusable state.
                dictDecompressed = false;
                this.pclass.decompressor.Decompress(this.pclass.fieldsStream, totalLength, offset, length, bytes, reuseIfPossible);
                // reset the decompressed state
                dictDecompressed = true;
                if (Asserts.Enabled && !(bytes.length == length))
                    throw new InvalidOperationException("bytes.length==length");
                documentInput = new ByteArrayDataInput(bytes.bytes, bytes.offset, bytes.length);
            }

            return new SerializedDocument(documentInput, length, numStoredFields);
        }

        private sealed class AnonymousDataInput : DataInput
        {
            internal int decompressed;
            internal void FillBuffer()
            {
                if (Asserts.Enabled && !(decompressed <= length))
                    throw new InvalidOperationException("decompressed<=length");
                if (decompressed == length)
                {
                    throw new EndOfStreamException();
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

                bytes.offset += (int)numBytes;
                bytes.length -= (int)numBytes;
            }

            private readonly BlockState pclass;
            private readonly int length;
            private readonly BytesRef bytes;

            public AnonymousDataInput(BlockState pclass, BytesRef bytes, int length)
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
        prefetchedBlockIDCache[prefetchedBlockIDCacheIndex++ & PrefetchCacheMask] = blockID;
    }

    internal SerializedDocument DoSerializedDocument(int docID)
    {
        if (state.Contains(docID) == false)
        {
            fieldsStream.Seek(indexReader.GetStartPointer(docID));
            state.Reset(docID);
        }

        if (Asserts.Enabled && !state.Contains(docID))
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

        if (version != VersionCurrent)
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
            int fieldNumber = (int)(infoAndBits >>> TypeBits);
            FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldNumber);
            if (fieldInfo == null)
            {
                throw new CorruptIndexException("Unknown field number: " + fieldNumber + ", docID=" + docID, fieldsStream);
            }

            int bits = (int)(infoAndBits & TypeMask);
            if (Asserts.Enabled && !(bits <= NumericDouble))
                throw new InvalidOperationException("bits=" + Integer.ToHexString(bits));

            switch (visitor.NeedsField(fieldInfo))
            {
                case StoredFieldVisitor.Status.Yes:
                    ReadField(doc.@in, visitor, fieldInfo, bits, fieldsStream);
                    break;
                case StoredFieldVisitor.Status.No:
                    if (fieldIDX == doc.numStoredFields - 1)
                    {
                        // don't skipField on last field value; treat like STOP
                        return;
                    }

                    SkipField(doc.@in, bits, fieldsStream);
                    break;
                case StoredFieldVisitor.Status.Stop:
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
        return new Lucene90CompressingStoredFieldsReader(this, true, original.MergeInstanceFieldsStream().Clone());
    }

    /// <summary>
    /// Returns the input for merge instances, opening the data file again if needed.
    /// </summary>
    private IndexInput MergeInstanceFieldsStream()
    {
        lock (this)
        {
            if (Asserts.Enabled && !(original == this))
                throw new InvalidOperationException("original==this");
            EnsureOpen();
            if (mergeInstanceFieldsStream == null)
            {
                IOContext context = MergeInstanceContext();
                if (fieldsStream.IsEfficientFor(context))
                {
                    mergeInstanceFieldsStream = fieldsStream;
                }
                else
                {
                    try
                    {
                        mergeInstanceFieldsStream = directory.OpenInput(fieldsStreamFN, context);
                    }
                    catch (FileNotFoundException)
                    {
                        // an open reader outlives its files, so read through the input it already holds
                        mergeInstanceFieldsStream = fieldsStream;
                    }
                }
            }

            return mergeInstanceFieldsStream;
        }
    }

    /// <summary>
    /// Returns the context merge instances read the data file with.
    /// </summary>
    private IOContext MergeInstanceContext()
    {
        return IOContext.Merge().WithHints([.. dataContext.RemoveHints(typeof(DataAccessHint)).ToArray(), DataAccessHint.Sequential]);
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
        if (version != VersionCurrent)
        {
            throw new InvalidOperationException("getNumDirtyDocs should only ever get called when the reader is on the current version");
        }

        if (Asserts.Enabled && !(numDirtyDocs >= 0))
            throw new InvalidOperationException("numDirtyDocs>=0");
        return numDirtyDocs;
    }

    internal long GetNumDirtyChunks()
    {
        if (version != VersionCurrent)
        {
            throw new InvalidOperationException("getNumDirtyChunks should only ever get called when the reader is on the current version");
        }

        if (Asserts.Enabled && !(numDirtyChunks >= 0))
            throw new InvalidOperationException("numDirtyChunks>=0");
        return numDirtyChunks;
    }

    internal long GetNumChunks()
    {
        if (version != VersionCurrent)
        {
            throw new InvalidOperationException("getNumChunks should only ever get called when the reader is on the current version");
        }

        if (Asserts.Enabled && !(numChunks >= 0))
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
