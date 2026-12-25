using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingStoredFieldsReader;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// <see cref="Lucene.Codecs.StoredFieldsWriter"/> impl for <see cref="Lucene90CompressingStoredFieldsFormat"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene90CompressingStoredFieldsWriter : StoredFieldsWriter
{
    /// <summary>
    /// Extension of stored fields file
    /// </summary>
    public static readonly string FieldsExtension = "fdt";
    /// <summary>
    /// Extension of stored fields index
    /// </summary>
    public static readonly string IndexExtension = "fdx";
    /// <summary>
    /// Extension of stored fields meta
    /// </summary>
    public static readonly string MetaExtension = "fdm";
    /// <summary>
    /// Codec name for the index.
    /// </summary>
    public static readonly string IndexCodecName = "Lucene90FieldsIndex";
    internal const int String = 0x00;
    internal const int ByteArr = 0x01;
    internal const int NumericInt = 0x02;
    internal const int NumericFloat = 0x03;
    internal const int NumericLong = 0x04;
    internal const int NumericDouble = 0x05;
    internal static readonly int TypeBits = PackedInts.BitsRequired(NumericDouble);
    internal static readonly int TypeMask = (int)PackedInts.MaxValue(TypeBits);
    internal static readonly int VersionStart = 1;
    internal static readonly int VersionCurrent = VersionStart;
    internal static readonly int MetaVersionStart = 0;
    private readonly string segment;
    private FieldsIndexWriter indexWriter;
    private IndexOutput metaStream, fieldsStream;
    private Compressor compressor;
    private readonly CompressionMode compressionMode;
    private readonly int chunkSize;
    private readonly int maxDocsPerChunk;
    private readonly ByteBuffersDataOutput bufferedDocs;
    // number of stored fields
    private int[] numStoredFields;
    // end offsets in bufferedDocs
    private int[] endOffsets;
    // doc ID at the beginning of the chunk
    private int docBase;
    // docBase + numBufferedDocs == current doc ID
    private int numBufferedDocs;
    private long numChunks;
    // number of incomplete compressed blocks written
    private long numDirtyChunks;
    // cumulative number of missing docs in incomplete chunks
    private long numDirtyDocs;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal Lucene90CompressingStoredFieldsWriter(Directory directory, SegmentInfo si, string segmentSuffix, IOContext context, string formatName, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift)
    {
        if (Asserts.Enabled && !(directory != null))
            throw new InvalidOperationException("directory!=null");
        this.segment = si.name;
        this.compressionMode = compressionMode;
        this.compressor = compressionMode.NewCompressor();
        this.chunkSize = chunkSize;
        this.maxDocsPerChunk = maxDocsPerChunk;
        this.docBase = 0;
        this.bufferedDocs = ByteBuffersDataOutput.NewResettableInstance();
        this.numStoredFields = new int[16];
        this.endOffsets = new int[16];
        this.numBufferedDocs = 0;
        try
        {
            metaStream = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, segmentSuffix, MetaExtension), context);
            CodecUtil.WriteIndexHeader(metaStream, IndexCodecName + "Meta", VersionCurrent, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(IndexCodecName + "Meta", segmentSuffix) == metaStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(INDEX_CODEC_NAME+\"Meta\",segmentSuffix)==metaStream.GetFilePointer()");
            fieldsStream = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, segmentSuffix, FieldsExtension), context.Union(DataAccessHint.Sequential, NoReuseHint.Instance));
            CodecUtil.WriteIndexHeader(fieldsStream, formatName, VersionCurrent, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(formatName, segmentSuffix) == fieldsStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(formatName,segmentSuffix)==fieldsStream.GetFilePointer()");
            indexWriter = new FieldsIndexWriter(directory, segment, segmentSuffix, IndexExtension, IndexCodecName, si.GetId(), blockShift, context);
            metaStream.WriteVInt(chunkSize);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, metaStream, fieldsStream, indexWriter);
            throw;
        }
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(metaStream, fieldsStream, indexWriter, compressor);
        }
        finally
        {
            metaStream = null;
            fieldsStream = null;
            indexWriter = null;
            compressor = null;
        }
    }

    private int numStoredFieldsInDoc;
    public override void StartDocument()
    {
    }

    public override void FinishDocument()
    {
        if (numBufferedDocs == this.numStoredFields.Length)
        {
            int newLength = ArrayUtil.Oversize(numBufferedDocs + 1, 4);
            this.numStoredFields = ArrayUtil.GrowExact(this.numStoredFields, newLength);
            endOffsets = ArrayUtil.GrowExact(endOffsets, newLength);
        }

        this.numStoredFields[numBufferedDocs] = numStoredFieldsInDoc;
        numStoredFieldsInDoc = 0;
        endOffsets[numBufferedDocs] = checked((int)bufferedDocs.Size());
        ++numBufferedDocs;
        if (TriggerFlush())
        {
            Flush(false);
        }
    }

    private static void SaveInts(int[] values, int length, DataOutput @out)
    {
        if (length == 1)
        {
            @out.WriteVInt(values[0]);
        }
        else
        {
            StoredFieldsInts.WriteInts(values, 0, length, @out);
        }
    }

    private void WriteHeader(int docBase, int numBufferedDocs, int[] numStoredFields, int[] lengths, bool sliced, bool dirtyChunk)
    {
        int slicedBit = sliced ? 1 : 0;
        int dirtyBit = dirtyChunk ? 2 : 0;
        // save docBase and numBufferedDocs
        fieldsStream.WriteVInt(docBase);
        fieldsStream.WriteVInt((numBufferedDocs << 2) | dirtyBit | slicedBit);
        // save numStoredFields
        SaveInts(numStoredFields, numBufferedDocs, fieldsStream);
        // save lengths
        SaveInts(lengths, numBufferedDocs, fieldsStream);
    }

    private bool TriggerFlush()
    {
        return bufferedDocs.Size() >= chunkSize || numBufferedDocs >= maxDocsPerChunk;
    }

    private void Flush(bool force)
    {
        if (Asserts.Enabled && !(TriggerFlush() != force))
            throw new InvalidOperationException("TriggerFlush()!=force");
        numChunks++;
        if (force)
        {
            // incomplete: we had to force this flush
            numDirtyChunks++;
            numDirtyDocs += numBufferedDocs;
        }

        indexWriter.WriteIndex(numBufferedDocs, fieldsStream.GetFilePointer());
        // transform end offsets into lengths
        int[] lengths = endOffsets;
        for (int i = numBufferedDocs - 1; i > 0; --i)
        {
            lengths[i] = endOffsets[i] - endOffsets[i - 1];
            if (Asserts.Enabled && !(lengths[i] >= 0))
                throw new InvalidOperationException("lengths[i]>=0");
        }

        bool sliced = bufferedDocs.Size() >= 2L * chunkSize;
        bool dirtyChunk = force;
        WriteHeader(docBase, numBufferedDocs, numStoredFields, lengths, sliced, dirtyChunk);
        ByteBuffersDataInput bytebuffers = bufferedDocs.ToDataInput();
        // compress stored fields to fieldsStream.
        if (sliced)
        {
            // big chunk, slice it, using ByteBuffersDataInput ignore memory copy
            int capacity = (int)bytebuffers.Length();
            for (int compressed = 0; compressed < capacity; compressed += chunkSize)
            {
                int l = Math.Min(chunkSize, capacity - compressed);
                ByteBuffersDataInput bbdi = bytebuffers.Slice(compressed, l);
                compressor.Compress(bbdi, fieldsStream);
            }
        }
        else
        {
            compressor.Compress(bytebuffers, fieldsStream);
        }

        // reset
        docBase += numBufferedDocs;
        numBufferedDocs = 0;
        bufferedDocs.Reset();
    }

    public override void WriteField(FieldInfo info, int value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | NumericInt;
        bufferedDocs.WriteVLong(infoAndBits);
        bufferedDocs.WriteZInt(value);
    }

    public override void WriteField(FieldInfo info, long value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | NumericLong;
        bufferedDocs.WriteVLong(infoAndBits);
        WriteTLong(bufferedDocs, value);
    }

    public override void WriteField(FieldInfo info, float value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | NumericFloat;
        bufferedDocs.WriteVLong(infoAndBits);
        WriteZFloat(bufferedDocs, value);
    }

    public override void WriteField(FieldInfo info, double value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | NumericDouble;
        bufferedDocs.WriteVLong(infoAndBits);
        WriteZDouble(bufferedDocs, value);
    }

    public override void WriteField(FieldInfo info, BytesRef value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | ByteArr;
        bufferedDocs.WriteVLong(infoAndBits);
        bufferedDocs.WriteVInt(value.length);
        bufferedDocs.WriteBytes(value.bytes, value.offset, value.length);
    }

    public override void WriteField(FieldInfo info, StoredFieldDataInput value)
    {
        int length = value.GetLength();
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | ByteArr;
        bufferedDocs.WriteVLong(infoAndBits);
        bufferedDocs.WriteVInt(length);
        bufferedDocs.CopyBytes(value.GetDataInput(), length);
    }

    public override void WriteField(FieldInfo info, string value)
    {
        ++numStoredFieldsInDoc;
        long infoAndBits = (((long)info.number) << TypeBits) | String;
        bufferedDocs.WriteVLong(infoAndBits);
        bufferedDocs.WriteString(value);
    }

    // -0 isn't compressed.
    internal static readonly int NegativeZeroFloat = FloatUtils.FloatToIntBits(-0F);
    internal static readonly long NegativeZeroDouble = DoubleUtils.DoubleToInt64Bits(-0d);
    // for compression of timestamps
    internal const long Second = 1000L;
    internal const long Hour = 60 * 60 * Second;
    internal const long Day = 24 * Hour;
    internal const int SecondEncoding = 0x40;
    internal const int HourEncoding = 0x80;
    internal const int DayEncoding = 0xC0;
    /// <summary>
    /// <para>
    /// Writes a float in a variable-length format. Writes between one and five bytes. Small integral
    /// values typically take fewer bytes.
    /// </para>
    /// <para>
    /// ZFloat --&gt; Header, Bytes*?
    /// </para>
    /// <list type="bullet">
    /// <item><description>Header --&gt; Uint8. When it is equal to 0xFF then the value
    ///       is negative and stored in the next 4 bytes. Otherwise if the first bit is set then the
    ///       other bits in the header encode the value plus one and no other bytes are read.
    ///       Otherwise, the value is a positive float value whose first byte is the header, and 3
    ///       bytes need to be read to complete it.</description></item>
    /// <item><description>Bytes --&gt; Potential additional bytes to read depending on the header.</description></item>
    /// </list>
    /// </summary>
    internal static void WriteZFloat(DataOutput @out, float f)
    {
        int intVal = (int)f;
        int floatBits = FloatUtils.FloatToIntBits(f);
        if (f == intVal && intVal >= -1 && intVal <= 0x7D && floatBits != NegativeZeroFloat)
        {
            // small integer value [-1..125]: single byte
            @out.WriteByte((byte)(0x80 | (1 + intVal)));
        }
        else if ((floatBits >>> 31) == 0)
        {
            // other positive floats: 4 bytes
            @out.WriteByte((byte)(floatBits >> 24));
            @out.WriteShort((short)(floatBits >>> 8));
            @out.WriteByte((byte)floatBits);
        }
        else
        {
            // other negative float: 5 bytes
            @out.WriteByte((byte)0xFF);
            @out.WriteInt(floatBits);
        }
    }

    /// <summary>
    /// <para>
    /// Writes a float in a variable-length format. Writes between one and five bytes. Small integral
    /// values typically take fewer bytes.
    /// </para>
    /// <para>
    /// ZFloat --&gt; Header, Bytes*?
    /// </para>
    /// <list type="bullet">
    /// <item><description>Header --&gt; Uint8. When it is equal to 0xFF then the value
    ///       is negative and stored in the next 8 bytes. When it is equal to 0xFE then the value is
    ///       stored as a float in the next 4 bytes. Otherwise if the first bit is set then the other
    ///       bits in the header encode the value plus one and no other bytes are read. Otherwise, the
    ///       value is a positive float value whose first byte is the header, and 7 bytes need to be
    ///       read to complete it.</description></item>
    /// <item><description>Bytes --&gt; Potential additional bytes to read depending on the header.</description></item>
    /// </list>
    /// </summary>
    internal static void WriteZDouble(DataOutput @out, double d)
    {
        int intVal = (int)d;
        long doubleBits = DoubleUtils.DoubleToInt64Bits(d);
        if (d == intVal && intVal >= -1 && intVal <= 0x7C && doubleBits != NegativeZeroDouble)
        {
            // small integer value [-1..124]: single byte
            @out.WriteByte((byte)(0x80 | (intVal + 1)));
            return;
        }
        else if (d == (float)d)
        {
            // d has an accurate float representation: 5 bytes
            @out.WriteByte((byte)0xFE);
            @out.WriteInt(FloatUtils.FloatToIntBits((float)d));
        }
        else if ((doubleBits >>> 63) == 0)
        {
            // other positive doubles: 8 bytes
            @out.WriteByte((byte)(doubleBits >> 56));
            @out.WriteInt((int)(doubleBits >>> 24));
            @out.WriteShort((short)(doubleBits >>> 8));
            @out.WriteByte((byte)doubleBits);
        }
        else
        {
            // other negative doubles: 9 bytes
            @out.WriteByte((byte)0xFF);
            @out.WriteLong(doubleBits);
        }
    }

    // T for "timestamp"
    /// <summary>
    /// <para>
    /// Writes a long in a variable-length format. Writes between one and ten bytes. Small values or
    /// values representing timestamps with day, hour or second precision typically require fewer
    /// bytes.
    /// </para>
    /// <para>
    /// ZLong --&gt; Header, Bytes*?
    /// </para>
    /// <list type="bullet">
    /// <item><description>Header --&gt; The first two bits indicate the compression scheme:
    ///       <list type="bullet">
    /// <item><description>00 - uncompressed</description></item>
    /// <item><description>01 - multiple of 1000 (second)</description></item>
    /// <item><description>10 - multiple of 3600000 (hour)</description></item>
    /// <item><description>11 - multiple of 86400000 (day)</description></item>
    /// </list>
    /// <para>
    ///       Then the next bit is a continuation bit, indicating whether more bytes need to be read,
    ///       and the last 5 bits are the lower bits of the encoded value. In order to reconstruct the
    ///       value, you need to combine the 5 lower bits of the header with a vLong in the next bytes
    ///       (if the continuation bit is set to 1). Then zigzag-decode it and finally multiply by the multiple corresponding to the compression
    ///       scheme.</para></description></item>
    /// <item><description>Bytes --&gt; Potential additional bytes to read depending on the header.</description></item>
    /// </list>
    ///
    /// </summary>
    internal static void WriteTLong(DataOutput @out, long l)
    {
        int header;
        if (l % Second != 0)
        {
            header = 0;
        }
        else if (l % Day == 0)
        {
            // timestamp with day precision
            header = DayEncoding;
            l /= Day;
        }
        else if (l % Hour == 0)
        {
            // timestamp with hour precision, or day precision with a timezone
            header = HourEncoding;
            l /= Hour;
        }
        else
        {
            // timestamp with second precision
            header = SecondEncoding;
            l /= Second;
        }

        long zigZagL = BitUtil.ZigZagEncode(l);
        // last 5 bits
        header |= (int)(zigZagL & 0x1F);
        long upperBits = zigZagL >>> 5;
        if (upperBits != 0)
        {
            header |= 0x20;
        }

        @out.WriteByte((byte)header);
        if (upperBits != 0)
        {
            @out.WriteVLong(upperBits);
        }
    }

    public override void Finish(int numDocs)
    {
        if (numBufferedDocs > 0)
        {
            Flush(true);
        }
        else
        {
            if (Asserts.Enabled && !(bufferedDocs.Size() == 0))
                throw new InvalidOperationException("bufferedDocs.Count==0");
        }

        if (docBase != numDocs)
        {
            throw new Exception("Wrote " + docBase + " docs, finish called with numDocs=" + numDocs);
        }

        indexWriter.Finish(numDocs, fieldsStream.GetFilePointer(), metaStream);
        metaStream.WriteVLong(numChunks);
        metaStream.WriteVLong(numDirtyChunks);
        metaStream.WriteVLong(numDirtyDocs);
        CodecUtil.WriteFooter(metaStream);
        CodecUtil.WriteFooter(fieldsStream);
        if (Asserts.Enabled && !(bufferedDocs.Size() == 0))
            throw new InvalidOperationException("bufferedDocs.Count==0");
    }

    // bulk merge is scary: its caused corruption bugs in the past.
    // we try to be extra safe with this impl, but add an escape hatch to
    // have a workaround for undiscovered bugs.
    internal static readonly string BulkMergeEnabledSysprop = typeof(Lucene90CompressingStoredFieldsWriter).GetName() + ".enableBulkMerge";
    internal static readonly bool BulkMergeEnabled;
    static Lucene90CompressingStoredFieldsWriter()
    {
        bool v = true;
        try
        {
            v = bool.Parse(JavaSystem.GetProperty(BulkMergeEnabledSysprop, "true"));
        }
        catch (SecurityException)
        {
        }

        BulkMergeEnabled = v;
    }

    private void CopyOneDoc(Lucene90CompressingStoredFieldsReader reader, int docID)
    {
        if (Asserts.Enabled && !(reader.GetVersion() == VersionCurrent))
            throw new InvalidOperationException("reader.GetVersion()==VERSION_CURRENT");
        SerializedDocument doc = reader.DoSerializedDocument(docID);
        StartDocument();
        bufferedDocs.CopyBytes(doc.@in, doc.length);
        numStoredFieldsInDoc = doc.numStoredFields;
        FinishDocument();
    }

    private void CopyChunks(MergeState mergeState, CompressingStoredFieldsMergeSub sub, int fromDocID, int toDocID)
    {
        Lucene90CompressingStoredFieldsReader reader = (Lucene90CompressingStoredFieldsReader)mergeState.storedFieldsReaders[sub.readerIndex];
        if (Asserts.Enabled && !(reader.GetVersion() == VersionCurrent))
            throw new InvalidOperationException("reader.GetVersion()==VERSION_CURRENT");
        if (Asserts.Enabled && !(reader.GetChunkSize() == chunkSize))
            throw new InvalidOperationException("reader.GetChunkSize()==chunkSize");
        if (Asserts.Enabled && !(reader.GetCompressionMode() == compressionMode))
            throw new InvalidOperationException("reader.GetCompressionMode()==compressionMode");
        if (Asserts.Enabled && !(!TooDirty(reader)))
            throw new InvalidOperationException("!TooDirty(reader)");
        if (Asserts.Enabled && !(mergeState.liveDocs[sub.readerIndex] == null))
            throw new InvalidOperationException("mergeState.liveDocs[sub.readerIndex]==null");
        int docID = fromDocID;
        FieldsIndex index = reader.GetIndexReader();
        // copy docs that belong to the previous chunk
        while (docID < toDocID && reader.IsLoaded(docID))
        {
            CopyOneDoc(reader, docID++);
        }

        if (docID >= toDocID)
        {
            return;
        }

        // copy chunks
        long fromPointer = index.GetStartPointer(docID);
        long toPointer = toDocID == sub.maxDoc ? reader.GetMaxPointer() : index.GetStartPointer(toDocID);
        if (fromPointer < toPointer)
        {
            if (numBufferedDocs > 0)
            {
                Flush(true);
            }

            IndexInput rawDocs = reader.GetFieldsStream();
            rawDocs.Seek(fromPointer);
            do
            {
                int @base = rawDocs.ReadVInt();
                int code = rawDocs.ReadVInt();
                int bufferedDocs = code >>> 2;
                if (@base != docID)
                {
                    throw new CorruptIndexException("invalid state: base=" + @base + ", docID=" + docID, rawDocs);
                }

                // write a new index entry and new header for this chunk.
                indexWriter.WriteIndex(bufferedDocs, fieldsStream.GetFilePointer());
                // rebase
                fieldsStream.WriteVInt(docBase);
                fieldsStream.WriteVInt(code);
                docID += bufferedDocs;
                docBase += bufferedDocs;
                if (docID > toDocID)
                {
                    throw new CorruptIndexException("invalid state: base=" + @base + ", count=" + bufferedDocs + ", toDocID=" + toDocID, rawDocs);
                }

                // copy bytes until the next chunk boundary (or end of chunk data).
                // using the stored fields index for this isn't the most efficient, but fast enough
                // and is a source of redundancy for detecting bad things.
                long endChunkPointer;
                if (docID == sub.maxDoc)
                {
                    endChunkPointer = reader.GetMaxPointer();
                }
                else
                {
                    endChunkPointer = index.GetStartPointer(docID);
                }

                fieldsStream.CopyBytes(rawDocs, endChunkPointer - rawDocs.GetFilePointer());
                ++numChunks;
                bool dirtyChunk = (code & 2) != 0;
                if (dirtyChunk)
                {
                    if (Asserts.Enabled && !(bufferedDocs < maxDocsPerChunk))
                        throw new InvalidOperationException("bufferedDocs<maxDocsPerChunk");
                    ++numDirtyChunks;
                    numDirtyDocs += bufferedDocs;
                }

                fromPointer = endChunkPointer;
            }
            while (fromPointer < toPointer);
        }

        // copy leftover docs that don't form a complete chunk
        if (Asserts.Enabled && !(reader.IsLoaded(docID) == false))
            throw new InvalidOperationException("reader.IsLoaded(docID)==false");
        while (docID < toDocID)
        {
            CopyOneDoc(reader, docID++);
        }
    }

    public override int Merge(MergeState mergeState)
    {
        MatchingReaders matchingReaders = new MatchingReaders(mergeState);
        MergeVisitor[] visitors = new MergeVisitor[mergeState.storedFieldsReaders.Length];
        IList<CompressingStoredFieldsMergeSub> subs = new List<CompressingStoredFieldsMergeSub>(mergeState.storedFieldsReaders.Length);
        for (int i = 0; i < mergeState.storedFieldsReaders.Length; i++)
        {
            StoredFieldsReader reader = mergeState.storedFieldsReaders[i];
            mergeState.CheckAborted();
            reader.CheckIntegrity(mergeState.oneMerge);
            MergeStrategy mergeStrategy = GetMergeStrategy(mergeState, matchingReaders, i);
            if (mergeStrategy == MergeStrategy.Visitor)
            {
                visitors[i] = new MergeVisitor(this, mergeState, i);
            }

            subs.Add(new CompressingStoredFieldsMergeSub(mergeState, mergeStrategy, i));
        }

        int docCount = 0;
        DocIDMerger<CompressingStoredFieldsMergeSub> docIDMerger = DocIDMerger<CompressingStoredFieldsMergeSub>.Of(subs, mergeState.needsIndexSort);
        CompressingStoredFieldsMergeSub sub = docIDMerger.Next();
        while (sub != null)
        {
            if (Asserts.Enabled && !(sub.mappedDocID == docCount))
                throw new InvalidOperationException(sub.mappedDocID + " != " + docCount);
            StoredFieldsReader reader = mergeState.storedFieldsReaders[sub.readerIndex];
            if (sub.mergeStrategy == MergeStrategy.Bulk)
            {
                int fromDocID = sub.docID;
                int toDocID = fromDocID;
                CompressingStoredFieldsMergeSub current = sub;
                while ((sub = docIDMerger.Next()) == current)
                {
                    ++toDocID;
                    if (Asserts.Enabled && !(sub.docID == toDocID))
                        throw new InvalidOperationException("sub.docID==toDocID");
                }

                // exclusive bound
                ++toDocID;
                CopyChunks(mergeState, current, fromDocID, toDocID);
                docCount += (toDocID - fromDocID);
            }
            else if (sub.mergeStrategy == MergeStrategy.Doc)
            {
                CopyOneDoc((Lucene90CompressingStoredFieldsReader)reader, sub.docID);
                ++docCount;
                sub = docIDMerger.Next();
            }
            else if (sub.mergeStrategy == MergeStrategy.Visitor)
            {
                if (Asserts.Enabled && !(visitors[sub.readerIndex] != null))
                    throw new InvalidOperationException("visitors[sub.readerIndex]!=null");
                StartDocument();
                reader.Document(sub.docID, visitors[sub.readerIndex]);
                FinishDocument();
                ++docCount;
                sub = docIDMerger.Next();
            }
            else
            {
                throw new InvalidOperationException("Unknown merge strategy [" + sub.mergeStrategy.Name() + "]");
            }
        }

        Finish(docCount);
        return docCount;
    }

    /// <summary>
    /// <para>
    /// Returns true if we should recompress this reader, even though we could bulk merge compressed
    /// data
    /// </para>
    /// <para>
    /// The last chunk written for a segment is typically incomplete, so without recompressing, in
    /// some worst-case situations (e.g. frequent reopen with tiny flushes), over time the compression
    /// ratio can degrade. This is a safety switch.
    /// </para>
    /// </summary>
    internal bool TooDirty(Lucene90CompressingStoredFieldsReader candidate)
    {
        // A segment is considered dirty only if it has enough dirty docs to make a full block
        // AND more than 1% blocks are dirty.
        return candidate.GetNumDirtyDocs() > maxDocsPerChunk && candidate.GetNumDirtyChunks() * 100 > candidate.GetNumChunks();
    }

    private enum MergeStrategy
    {
        /// <summary>
        /// Copy chunk by chunk in a compressed format
        /// </summary>
        Bulk,
        /// <summary>
        /// Copy document by document in a decompressed format
        /// </summary>
        Doc,
        /// <summary>
        /// Copy field by field of decompressed documents
        /// </summary>
        Visitor
    }

    private MergeStrategy GetMergeStrategy(MergeState mergeState, MatchingReaders matchingReaders, int readerIndex)
    {
        StoredFieldsReader candidate = mergeState.storedFieldsReaders[readerIndex];
        if (matchingReaders.matchingReaders[readerIndex] == false || candidate is Lucene90CompressingStoredFieldsReader == false || ((Lucene90CompressingStoredFieldsReader)candidate).GetVersion() != VersionCurrent)
        {
            return MergeStrategy.Visitor;
        }

        Lucene90CompressingStoredFieldsReader reader = (Lucene90CompressingStoredFieldsReader)candidate;
        if (BulkMergeEnabled && reader.GetCompressionMode() == compressionMode && reader.GetChunkSize() == chunkSize && mergeState.liveDocs[readerIndex] == null && !TooDirty(reader))
        {
            return MergeStrategy.Bulk;
        }
        else
        {
            return MergeStrategy.Doc;
        }
    }

    private class CompressingStoredFieldsMergeSub : DocIDMerger<CompressingStoredFieldsMergeSub>.Sub
    {
        internal readonly int readerIndex;
        internal readonly int maxDoc;
        internal readonly MergeStrategy mergeStrategy;
        internal int docID = -1;
        internal CompressingStoredFieldsMergeSub(MergeState mergeState, MergeStrategy mergeStrategy, int readerIndex) : base(mergeState.docMaps[readerIndex])
        {
            this.readerIndex = readerIndex;
            this.mergeStrategy = mergeStrategy;
            this.maxDoc = mergeState.maxDocs[readerIndex];
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == maxDoc)
            {
                return NoMoreDocs;
            }
            else
            {
                return docID;
            }
        }
    }

    public override long RamBytesUsed()
    {
        return bufferedDocs.RamBytesUsed() + numStoredFields.Length * (long)sizeof(int) + endOffsets.Length * (long)sizeof(int);
    }
}
