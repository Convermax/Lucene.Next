using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using Nito.Collections;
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
using System.Globalization;

namespace Lucene.Codecs.Lucene90.Compressing;
public sealed class Lucene90CompressingTermVectorsWriter : TermVectorsWriter, Accountable
{
    internal static readonly string VECTORS_EXTENSION = "tvd";
    internal static readonly string VECTORS_INDEX_EXTENSION = "tvx";
    internal static readonly string VECTORS_META_EXTENSION = "tvm";
    internal static readonly string VECTORS_INDEX_CODEC_NAME = "Lucene90TermVectorsIndex";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    internal static readonly int META_VERSION_START = 0;
    internal static readonly int PACKED_BLOCK_SIZE = 64;
    internal static readonly int POSITIONS = 0x01;
    internal static readonly int OFFSETS = 0x02;
    internal static readonly int PAYLOADS = 0x04;
    internal static readonly int FLAGS_BITS = DirectWriter.BitsRequired(POSITIONS | OFFSETS | PAYLOADS);
    private readonly string segment;
    private FieldsIndexWriter indexWriter;
    private Lucene.Store.IndexOutput metaStream, vectorsStream;
    private readonly CompressionMode compressionMode;
    private readonly Compressor compressor;
    private readonly int chunkSize;
    // number of chunks
    private long numChunks;
    // number of incomplete compressed blocks written
    private long numDirtyChunks;
    // cumulative number of docs in incomplete chunks
    private long numDirtyDocs;
    /// <summary>
    /// a pending doc
    /// </summary>
    private class DocData
    {
        internal readonly int numFields;
        internal readonly Deque<FieldData> fields;
        internal readonly int posStart, offStart, payStart;
        internal DocData(int numFields, int posStart, int offStart, int payStart, Lucene90CompressingTermVectorsWriter pclass)
        {
            this.pclass = pclass;
            this.numFields = numFields;
            this.fields = new Deque<FieldData>(numFields);
            this.posStart = posStart;
            this.offStart = offStart;
            this.payStart = payStart;
        }

        internal virtual FieldData AddField(int fieldNum, int numTerms, bool positions, bool offsets, bool payloads)
        {
            FieldData field;
            if (fields.IsEmpty())
            {
                field = new FieldData(fieldNum, numTerms, positions, offsets, payloads, posStart, offStart, payStart, pclass);
            }
            else
            {
                FieldData last = fields.GetLast();
                int posStart = last.posStart + (last.hasPositions ? last.totalPositions : 0);
                int offStart = last.offStart + (last.hasOffsets ? last.totalPositions : 0);
                int payStart = last.payStart + (last.hasPayloads ? last.totalPositions : 0);
                field = new FieldData(fieldNum, numTerms, positions, offsets, payloads, posStart, offStart, payStart, pclass);
            }

            fields.Add(field);
            return field;
        }
        private readonly Lucene90CompressingTermVectorsWriter pclass;
    }

    private DocData AddDocData(int numVectorFields)
    {
        FieldData last = null;
        for (IEnumerator<DocData> it = pendingDocs.DescendingIterator(); it.MoveNext();)
        {
            DocData ndoc = it.Current;
            if (!ndoc.fields.IsEmpty())
            {
                last = ndoc.fields.GetLast();
                break;
            }
        }

        DocData doc;
        if (last == null)
        {
            doc = new DocData(numVectorFields, 0, 0, 0, this);
        }
        else
        {
            int posStart = last.posStart + (last.hasPositions ? last.totalPositions : 0);
            int offStart = last.offStart + (last.hasOffsets ? last.totalPositions : 0);
            int payStart = last.payStart + (last.hasPayloads ? last.totalPositions : 0);
            doc = new DocData(numVectorFields, posStart, offStart, payStart, this);
        }

        pendingDocs.Add(doc);
        return doc;
    }

    /// <summary>
    /// a pending field
    /// </summary>
    private class FieldData
    {
        internal readonly bool hasPositions, hasOffsets, hasPayloads;
        internal readonly int fieldNum, flags, numTerms;
        internal readonly int[] freqs, prefixLengths, suffixLengths;
        internal readonly int posStart, offStart, payStart;
        internal int totalPositions;
        internal int ord;
        internal FieldData(int fieldNum, int numTerms, bool positions, bool offsets, bool payloads, int posStart, int offStart, int payStart, Lucene90CompressingTermVectorsWriter pclass)
        {
            this.pclass = pclass;
            this.fieldNum = fieldNum;
            this.numTerms = numTerms;
            this.hasPositions = positions;
            this.hasOffsets = offsets;
            this.hasPayloads = payloads;
            this.flags = (positions ? POSITIONS : 0) | (offsets ? OFFSETS : 0) | (payloads ? PAYLOADS : 0);
            this.freqs = new int[numTerms];
            this.prefixLengths = new int[numTerms];
            this.suffixLengths = new int[numTerms];
            this.posStart = posStart;
            this.offStart = offStart;
            this.payStart = payStart;
            totalPositions = 0;
            ord = 0;
        }

        internal virtual void AddTerm(int freq, int prefixLength, int suffixLength)
        {
            freqs[ord] = freq;
            prefixLengths[ord] = prefixLength;
            suffixLengths[ord] = suffixLength;
            ++ord;
        }

        internal virtual void AddPosition(int position, int startOffset, int length, int payloadLength)
        {
            if (hasPositions)
            {
                if (posStart + totalPositions == this.pclass.positionsBuf.Length)
                {
                    this.pclass.positionsBuf = ArrayUtil.Grow(this.pclass.positionsBuf);
                }

                this.pclass.positionsBuf[posStart + totalPositions] = position;
            }

            if (hasOffsets)
            {
                if (offStart + totalPositions == this.pclass.startOffsetsBuf.Length)
                {
                    int newLength = ArrayUtil.Oversize(offStart + totalPositions, 4);
                    this.pclass.startOffsetsBuf = ArrayUtil.GrowExact(this.pclass.startOffsetsBuf, newLength);
                    this.pclass.lengthsBuf = ArrayUtil.GrowExact(this.pclass.lengthsBuf, newLength);
                }

                this.pclass.startOffsetsBuf[offStart + totalPositions] = startOffset;
                this.pclass.lengthsBuf[offStart + totalPositions] = length;
            }

            if (hasPayloads)
            {
                if (payStart + totalPositions == this.pclass.payloadLengthsBuf.Length)
                {
                    this.pclass.payloadLengthsBuf = ArrayUtil.Grow(this.pclass.payloadLengthsBuf);
                }

                this.pclass.payloadLengthsBuf[payStart + totalPositions] = payloadLength;
            }

            ++totalPositions;
        }

        private readonly Lucene90CompressingTermVectorsWriter pclass;
    }

    // total number of docs seen
    private int numDocs;
    // pending docs
    private readonly Deque<DocData> pendingDocs;
    // current document
    private DocData curDoc;
    // current field
    private FieldData curField;
    private readonly BytesRef lastTerm;
    private int[] positionsBuf, startOffsetsBuf, lengthsBuf, payloadLengthsBuf;
    // buffered term suffixes
    private readonly ByteBuffersDataOutput termSuffixes;
    // buffered term payloads
    private readonly ByteBuffersDataOutput payloadBytes;
    private readonly BlockPackedWriter writer;
    // hard limit on number of docs per chunk
    private readonly int maxDocsPerChunk;
    private readonly ByteBuffersDataOutput scratchBuffer = ByteBuffersDataOutput.NewResettableInstance();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal Lucene90CompressingTermVectorsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, string segmentSuffix, Lucene.Store.IOContext context, string formatName, CompressionMode compressionMode, int chunkSize, int maxDocsPerChunk, int blockShift)
    {
        if (Asserts.Enabled && !(directory != null))
            throw new InvalidOperationException("directory!=null");
        this.segment = si.name;
        this.compressionMode = compressionMode;
        this.compressor = compressionMode.NewCompressor();
        this.chunkSize = chunkSize;
        this.maxDocsPerChunk = maxDocsPerChunk;
        numDocs = 0;
        pendingDocs = new Deque<DocData>();
        termSuffixes = ByteBuffersDataOutput.NewResettableInstance();
        payloadBytes = ByteBuffersDataOutput.NewResettableInstance();
        lastTerm = new BytesRef(ArrayUtil.Oversize(30, 1));
        try
        {
            metaStream = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, segmentSuffix, VECTORS_META_EXTENSION), context);
            CodecUtil.WriteIndexHeader(metaStream, VECTORS_INDEX_CODEC_NAME + "Meta", VERSION_CURRENT, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(VECTORS_INDEX_CODEC_NAME + "Meta", segmentSuffix) == metaStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(VECTORS_INDEX_CODEC_NAME+\"Meta\",segmentSuffix)==metaStream.GetFilePointer()");
            vectorsStream = directory.CreateOutput(IndexFileNames.SegmentFileName(segment, segmentSuffix, VECTORS_EXTENSION), context.Union(NoReuseHint.INSTANCE));
            CodecUtil.WriteIndexHeader(vectorsStream, formatName, VERSION_CURRENT, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(formatName, segmentSuffix) == vectorsStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(formatName,segmentSuffix)==vectorsStream.GetFilePointer()");
            indexWriter = new FieldsIndexWriter(directory, segment, segmentSuffix, VECTORS_INDEX_EXTENSION, VECTORS_INDEX_CODEC_NAME, si.GetId(), blockShift, context);
            metaStream.WriteVInt(PackedInts.VERSION_CURRENT);
            metaStream.WriteVInt(chunkSize);
            writer = new BlockPackedWriter(vectorsStream, PACKED_BLOCK_SIZE);
            positionsBuf = new int[1024];
            startOffsetsBuf = new int[1024];
            lengthsBuf = new int[1024];
            payloadLengthsBuf = new int[1024];
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, metaStream, vectorsStream, indexWriter, indexWriter);
            throw;
        }
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(metaStream, vectorsStream, indexWriter);
        }
        finally
        {
            metaStream = null;
            vectorsStream = null;
            indexWriter = null;
        }
    }

    public override void StartDocument(int numVectorFields)
    {
        curDoc = AddDocData(numVectorFields);
    }

    public override void FinishDocument()
    {
        // append the payload bytes of the doc after its terms
        payloadBytes.CopyTo(termSuffixes);
        payloadBytes.Reset();
        ++numDocs;
        if (TriggerFlush())
        {
            Flush(false);
        }

        curDoc = null;
    }

    public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
    {
        curField = curDoc.AddField(info.number, numTerms, positions, offsets, payloads);
        lastTerm.length = 0;
    }

    public override void FinishField()
    {
        curField = null;
    }

    public override void StartTerm(BytesRef term, int freq)
    {
        if (Asserts.Enabled && !(freq >= 1))
            throw new InvalidOperationException("freq>=1");
        int prefix;
        if (lastTerm.length == 0)
        {
            // no previous term: no bytes to write
            prefix = 0;
        }
        else
        {
            prefix = StringHelper.BytesDifference(lastTerm, term);
        }

        curField.AddTerm(freq, prefix, term.length - prefix);
        termSuffixes.WriteBytes(term.bytes, term.offset + prefix, term.length - prefix);
        // copy last term
        if (lastTerm.bytes.Length < term.length)
        {
            lastTerm.bytes = new byte[ArrayUtil.Oversize(term.length, 1)];
        }

        lastTerm.offset = 0;
        lastTerm.length = term.length;
        Array.Copy(term.bytes, term.offset, lastTerm.bytes, 0, term.length);
    }

    public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
    {
        if (Asserts.Enabled && !(curField.flags != 0))
            throw new InvalidOperationException("curField.flags!=0");
        curField.AddPosition(position, startOffset, endOffset - startOffset, payload == null ? 0 : payload.length);
        if (curField.hasPayloads && payload != null)
        {
            payloadBytes.WriteBytes(payload.bytes, payload.offset, payload.length);
        }
    }

    private bool TriggerFlush()
    {
        return termSuffixes.Size() >= chunkSize || pendingDocs.Count() >= maxDocsPerChunk;
    }

    private void Flush(bool force)
    {
        if (Asserts.Enabled && !(force != TriggerFlush()))
            throw new InvalidOperationException("force!=TriggerFlush()");
        int chunkDocs = pendingDocs.Count();
        if (Asserts.Enabled && !(chunkDocs > 0))
            throw new InvalidOperationException(Convert.ToString(chunkDocs, CultureInfo.InvariantCulture));
        numChunks++;
        if (force)
        {
            // incomplete: we had to force this flush
            numDirtyChunks++;
            numDirtyDocs += pendingDocs.Count();
        }

        // write the index file
        indexWriter.WriteIndex(chunkDocs, vectorsStream.GetFilePointer());
        int docBase = numDocs - chunkDocs;
        vectorsStream.WriteVInt(docBase);
        int dirtyBit = force ? 1 : 0;
        vectorsStream.WriteVInt((chunkDocs << 1) | dirtyBit);
        // total number of fields of the chunk
        int totalFields = FlushNumFields(chunkDocs);
        if (totalFields > 0)
        {
            // unique field numbers (sorted)
            int[] fieldNums = FlushFieldNums();
            // offsets in the array of unique field numbers
            FlushFields(totalFields, fieldNums);
            // flags (does the field have positions, offsets, payloads?)
            FlushFlags(totalFields, fieldNums);
            // number of terms of each field
            FlushNumTerms(totalFields);
            // prefix and suffix lengths for each field
            FlushTermLengths();
            // term freqs - 1 (because termFreq is always >=1) for each term
            FlushTermFreqs();
            // positions for all terms, when enabled
            FlushPositions();
            // offsets for all terms, when enabled
            FlushOffsets(fieldNums);
            // payload lengths for all terms, when enabled
            FlushPayloadLengths();
            // compress terms and payloads and write them to the output
            // using ByteBuffersDataInput reduce memory copy
            ByteBuffersDataInput content = termSuffixes.ToDataInput();
            compressor.Compress(content, vectorsStream);
        }

        // reset
        pendingDocs.Clear();
        curDoc = null;
        curField = null;
        termSuffixes.Reset();
    }

    private int FlushNumFields(int chunkDocs)
    {
        if (chunkDocs == 1)
        {
            int numFields = pendingDocs.GetFirst().numFields;
            vectorsStream.WriteVInt(numFields);
            return numFields;
        }
        else
        {
            writer.Reset(vectorsStream);
            int totalFields = 0;
            foreach (DocData dd in pendingDocs)
            {
                writer.Add(dd.numFields);
                totalFields += dd.numFields;
            }

            writer.Finish();
            return totalFields;
        }
    }

    /// <summary>
    /// Returns a sorted array containing unique field numbers
    /// </summary>
    private int[] FlushFieldNums()
    {
        IntHashSet fieldNumsSet = new IntHashSet();
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                fieldNumsSet.Add(fd.fieldNum);
            }
        }

        int[] fieldNums = fieldNumsSet.ToArray();
        DummyArrays.Sort(fieldNums);
        int numDistinctFields = fieldNums.Length;
        if (Asserts.Enabled && !(numDistinctFields > 0))
            throw new InvalidOperationException("numDistinctFields>0");
        int bitsRequired = PackedInts.BitsRequired(fieldNums[numDistinctFields - 1]);
        int token = (Math.Min(numDistinctFields - 1, 0x07) << 5) | bitsRequired;
        vectorsStream.WriteByte((byte)(token));
        if (numDistinctFields - 1 >= 0x07)
        {
            vectorsStream.WriteVInt(numDistinctFields - 1 - 0x07);
        }

        PackedInts.Writer writer = PackedInts.GetWriterNoHeader(vectorsStream, PackedInts.Format.PACKED, numDistinctFields, bitsRequired, 1);
        foreach (int fieldNum in fieldNums)
        {
            writer.Add(fieldNum);
        }

        writer.Finish();
        return fieldNums;
    }

    private void FlushFields(int totalFields, int[] fieldNums)
    {
        scratchBuffer.Reset();
        DirectWriter writer = DirectWriter.GetInstance(scratchBuffer, totalFields, DirectWriter.BitsRequired(fieldNums.Length - 1));
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                int fieldNumIndex = DummyArrays.BinarySearch(fieldNums, fd.fieldNum);
                if (Asserts.Enabled && !(fieldNumIndex >= 0))
                    throw new InvalidOperationException("fieldNumIndex>=0");
                writer.Add(fieldNumIndex);
            }
        }

        writer.Finish();
        vectorsStream.WriteVLong(scratchBuffer.Size());
        scratchBuffer.CopyTo(vectorsStream);
    }

    private void FlushFlags(int totalFields, int[] fieldNums)
    {
        // check if fields always have the same flags
        bool nonChangingFlags = true;
        int[] fieldFlags = new int[fieldNums.Length];
        DummyArrays.Fill(fieldFlags, -1);
            foreach (DocData dd in pendingDocs)
            {
                foreach (FieldData fd in dd.fields)
                {
                    int fieldNumOff = DummyArrays.BinarySearch(fieldNums, fd.fieldNum);
                    if (Asserts.Enabled && !(fieldNumOff >= 0))
                        throw new InvalidOperationException("fieldNumOff>=0");
                    if (fieldFlags[fieldNumOff] == -1)
                    {
                        fieldFlags[fieldNumOff] = fd.flags;
                    }
                    else if (fieldFlags[fieldNumOff] != fd.flags)
                    {
                        nonChangingFlags = false;
                        goto outer;
                    }
                }
            }
    outer:

        if (nonChangingFlags)
        {
            // write one flag per field num
            vectorsStream.WriteVInt(0);
            scratchBuffer.Reset();
            DirectWriter writer = DirectWriter.GetInstance(scratchBuffer, fieldFlags.Length, FLAGS_BITS);
            foreach (int flags in fieldFlags)
            {
                if (Asserts.Enabled && !(flags >= 0))
                    throw new InvalidOperationException("flags>=0");
                writer.Add(flags);
            }

            writer.Finish();
            vectorsStream.WriteVInt(checked((int)scratchBuffer.Size()));
            scratchBuffer.CopyTo(vectorsStream);
        }
        else
        {
            // write one flag for every field instance
            vectorsStream.WriteVInt(1);
            scratchBuffer.Reset();
            DirectWriter writer = DirectWriter.GetInstance(scratchBuffer, totalFields, FLAGS_BITS);
            foreach (DocData dd in pendingDocs)
            {
                foreach (FieldData fd in dd.fields)
                {
                    writer.Add(fd.flags);
                }
            }

            writer.Finish();
            vectorsStream.WriteVInt(checked((int)scratchBuffer.Size()));
            scratchBuffer.CopyTo(vectorsStream);
        }
    }

    private void FlushNumTerms(int totalFields)
    {
        int maxNumTerms = 0;
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                maxNumTerms |= fd.numTerms;
            }
        }

        int bitsRequired = DirectWriter.BitsRequired(maxNumTerms);
        vectorsStream.WriteVInt(bitsRequired);
        scratchBuffer.Reset();
        DirectWriter writer = DirectWriter.GetInstance(scratchBuffer, totalFields, bitsRequired);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                writer.Add(fd.numTerms);
            }
        }

        writer.Finish();
        vectorsStream.WriteVInt(checked((int)scratchBuffer.Size()));
        scratchBuffer.CopyTo(vectorsStream);
    }

    private void FlushTermLengths()
    {
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                for (int i = 0; i < fd.numTerms; ++i)
                {
                    writer.Add(fd.prefixLengths[i]);
                }
            }
        }

        writer.Finish();
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                for (int i = 0; i < fd.numTerms; ++i)
                {
                    writer.Add(fd.suffixLengths[i]);
                }
            }
        }

        writer.Finish();
    }

    private void FlushTermFreqs()
    {
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                for (int i = 0; i < fd.numTerms; ++i)
                {
                    writer.Add(fd.freqs[i] - 1);
                }
            }
        }

        writer.Finish();
    }

    private void FlushPositions()
    {
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                if (fd.hasPositions)
                {
                    int pos = 0;
                    for (int i = 0; i < fd.numTerms; ++i)
                    {
                        int previousPosition = 0;
                        for (int j = 0; j < fd.freqs[i]; ++j)
                        {
                            int position = positionsBuf[fd.posStart + pos++];
                            writer.Add(position - previousPosition);
                            previousPosition = position;
                        }
                    }

                    if (Asserts.Enabled && !(pos == fd.totalPositions))
                        throw new InvalidOperationException("pos==fd.totalPositions");
                }
            }
        }

        writer.Finish();
    }

    private void FlushOffsets(int[] fieldNums)
    {
        bool hasOffsets = false;
        long[] sumPos = new long[fieldNums.Length];
        long[] sumOffsets = new long[fieldNums.Length];
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                hasOffsets |= fd.hasOffsets;
                if (fd.hasOffsets && fd.hasPositions)
                {
                    int fieldNumOff = DummyArrays.BinarySearch(fieldNums, fd.fieldNum);
                    int pos = 0;
                    for (int i = 0; i < fd.numTerms; ++i)
                    {
                        sumPos[fieldNumOff] += positionsBuf[fd.posStart + fd.freqs[i] - 1 + pos];
                        sumOffsets[fieldNumOff] += startOffsetsBuf[fd.offStart + fd.freqs[i] - 1 + pos];
                        pos += fd.freqs[i];
                    }

                    if (Asserts.Enabled && !(pos == fd.totalPositions))
                        throw new InvalidOperationException("pos==fd.totalPositions");
                }
            }
        }

        if (!hasOffsets)
        {
            // nothing to do
            return;
        }

        float[] charsPerTerm = new float[fieldNums.Length];
        for (int i = 0; i < fieldNums.Length; ++i)
        {
            charsPerTerm[i] = (sumPos[i] <= 0 || sumOffsets[i] <= 0) ? 0 : (float)(((double)(sumOffsets[i]) / sumPos[i]));
        }

        // start offsets
        for (int i = 0; i < fieldNums.Length; ++i)
        {
            vectorsStream.WriteInt(FloatUtils.FloatToRawIntBits(charsPerTerm[i]));
        }

        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                if ((fd.flags & OFFSETS) != 0)
                {
                    int fieldNumOff = DummyArrays.BinarySearch(fieldNums, fd.fieldNum);
                    float cpt = charsPerTerm[fieldNumOff];
                    int pos = 0;
                    for (int i = 0; i < fd.numTerms; ++i)
                    {
                        int previousPos = 0;
                        int previousOff = 0;
                        for (int j = 0; j < fd.freqs[i]; ++j)
                        {
                            int position = fd.hasPositions ? positionsBuf[fd.posStart + pos] : 0;
                            int startOffset = startOffsetsBuf[fd.offStart + pos];
                            writer.Add(startOffset - previousOff - (int)((cpt * (position - previousPos))));
                            previousPos = position;
                            previousOff = startOffset;
                            ++pos;
                        }
                    }
                }
            }
        }

        writer.Finish();
        // lengths
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                if ((fd.flags & OFFSETS) != 0)
                {
                    int pos = 0;
                    for (int i = 0; i < fd.numTerms; ++i)
                    {
                        for (int j = 0; j < fd.freqs[i]; ++j)
                        {
                            writer.Add(lengthsBuf[fd.offStart + pos++] - fd.prefixLengths[i] - fd.suffixLengths[i]);
                        }
                    }

                    if (Asserts.Enabled && !(pos == fd.totalPositions))
                        throw new InvalidOperationException("pos==fd.totalPositions");
                }
            }
        }

        writer.Finish();
    }

    private void FlushPayloadLengths()
    {
        writer.Reset(vectorsStream);
        foreach (DocData dd in pendingDocs)
        {
            foreach (FieldData fd in dd.fields)
            {
                if (fd.hasPayloads)
                {
                    for (int i = 0; i < fd.totalPositions; ++i)
                    {
                        writer.Add(payloadLengthsBuf[fd.payStart + i]);
                    }
                }
            }
        }

        writer.Finish();
    }

    public override void Finish(int numDocs)
    {
        if (!pendingDocs.IsEmpty())
        {
            Flush(true);
        }

        if (numDocs != this.numDocs)
        {
            throw new Exception("Wrote " + this.numDocs + " docs, finish called with numDocs=" + numDocs);
        }

        indexWriter.Finish(numDocs, vectorsStream.GetFilePointer(), metaStream);
        metaStream.WriteVLong(numChunks);
        metaStream.WriteVLong(numDirtyChunks);
        metaStream.WriteVLong(numDirtyDocs);
        CodecUtil.WriteFooter(metaStream);
        CodecUtil.WriteFooter(vectorsStream);
    }

    public override void AddProx(int numProx, Lucene.Store.DataInput positions, Lucene.Store.DataInput offsets)
    {
        if (Asserts.Enabled && !((curField.hasPositions) == (positions != null)))
            throw new InvalidOperationException("(curField.hasPositions)==(positions!=null)");
        if (Asserts.Enabled && !((curField.hasOffsets) == (offsets != null)))
            throw new InvalidOperationException("(curField.hasOffsets)==(offsets!=null)");
        if (curField.hasPositions)
        {
            int posStart = curField.posStart + curField.totalPositions;
            if (posStart + numProx > positionsBuf.Length)
            {
                positionsBuf = ArrayUtil.Grow(positionsBuf, posStart + numProx);
            }

            int position = 0;
            if (curField.hasPayloads)
            {
                int payStart = curField.payStart + curField.totalPositions;
                if (payStart + numProx > payloadLengthsBuf.Length)
                {
                    payloadLengthsBuf = ArrayUtil.Grow(payloadLengthsBuf, payStart + numProx);
                }

                for (int i = 0; i < numProx; ++i)
                {
                    int code = positions.ReadVInt();
                    if ((code & 1) != 0)
                    {
                        // This position has a payload
                        int payloadLength = positions.ReadVInt();
                        payloadLengthsBuf[payStart + i] = payloadLength;
                        payloadBytes.CopyBytes(positions, payloadLength);
                    }
                    else
                    {
                        payloadLengthsBuf[payStart + i] = 0;
                    }

                    position += code >>> 1;
                    positionsBuf[posStart + i] = position;
                }
            }
            else
            {
                for (int i = 0; i < numProx; ++i)
                {
                    position += (positions.ReadVInt() >>> 1);
                    positionsBuf[posStart + i] = position;
                }
            }
        }

        if (curField.hasOffsets)
        {
            int offStart = curField.offStart + curField.totalPositions;
            if (offStart + numProx > startOffsetsBuf.Length)
            {
                int newLength = ArrayUtil.Oversize(offStart + numProx, 4);
                startOffsetsBuf = ArrayUtil.GrowExact(startOffsetsBuf, newLength);
                lengthsBuf = ArrayUtil.GrowExact(lengthsBuf, newLength);
            }

            int lastOffset = 0, startOffset, endOffset;
            for (int i = 0; i < numProx; ++i)
            {
                startOffset = lastOffset + offsets.ReadVInt();
                endOffset = startOffset + offsets.ReadVInt();
                lastOffset = endOffset;
                startOffsetsBuf[offStart + i] = startOffset;
                lengthsBuf[offStart + i] = endOffset - startOffset;
            }
        }

        curField.totalPositions += numProx;
    }

    // bulk merge is scary: its caused corruption bugs in the past.
    // we try to be extra safe with this impl, but add an escape hatch to
    // have a workaround for undiscovered bugs.
    internal static readonly string BULK_MERGE_ENABLED_SYSPROP = typeof(Lucene90CompressingTermVectorsWriter).GetName() + ".enableBulkMerge";
    internal static readonly bool BULK_MERGE_ENABLED;
    static Lucene90CompressingTermVectorsWriter()
    {
        bool v = true;
        try
        {
            v = bool.Parse(DummySystem.GetProperty(BULK_MERGE_ENABLED_SYSPROP, "true"));
        }
        catch (SecurityException _)
        {
        }

        BULK_MERGE_ENABLED = v;
    }

    private void CopyChunks(MergeState mergeState, CompressingTermVectorsSub sub, int fromDocID, int toDocID)
    {
        Lucene90CompressingTermVectorsReader reader = (Lucene90CompressingTermVectorsReader)(mergeState.termVectorsReaders[sub.readerIndex]);
        if (Asserts.Enabled && !(reader.GetVersion() == VERSION_CURRENT))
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
            AddAllDocVectors(reader[docID++], mergeState);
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
            // flush any pending chunks
            if (!pendingDocs.IsEmpty())
            {
                Flush(true);
            }

            IndexInput rawDocs = reader.GetVectorsStream();
            rawDocs.Seek(fromPointer);
            do
            {
                // iterate over each chunk. we use the vectors index to find chunk boundaries,
                // read the docstart + doccount from the chunk header (we write a new header, since doc
                // numbers will change),
                // and just copy the bytes directly.
                // read header
                int @base = rawDocs.ReadVInt();
                if (@base != docID)
                {
                    throw new Lucene.Index.CorruptIndexException("invalid state: base=" + @base + ", docID=" + docID, rawDocs);
                }

                int code = rawDocs.ReadVInt();
                int bufferedDocs = code >>> 1;
                // write a new index entry and new header for this chunk.
                indexWriter.WriteIndex(bufferedDocs, vectorsStream.GetFilePointer());
                // rebase
                vectorsStream.WriteVInt(numDocs);
                vectorsStream.WriteVInt(code);
                docID += bufferedDocs;
                numDocs += bufferedDocs;
                if (docID > toDocID)
                {
                    throw new Lucene.Index.CorruptIndexException("invalid state: base=" + @base + ", count=" + bufferedDocs + ", toDocID=" + toDocID, rawDocs);
                }

                // copy bytes until the next chunk boundary (or end of chunk data).
                // using the stored fields index for this isn't the most efficient, but fast enough
                // and is a source of redundancy for detecting bad things.
                long end;
                if (docID == sub.maxDoc)
                {
                    end = reader.GetMaxPointer();
                }
                else
                {
                    end = index.GetStartPointer(docID);
                }

                vectorsStream.CopyBytes(rawDocs, end - rawDocs.GetFilePointer());
                ++numChunks;
                bool dirtyChunk = (code & 1) != 0;
                if (dirtyChunk)
                {
                    numDirtyChunks++;
                    numDirtyDocs += bufferedDocs;
                }

                fromPointer = end;
            }
            while (fromPointer < toPointer);
        }

        // copy leftover docs that don't form a complete chunk
        if (Asserts.Enabled && !(reader.IsLoaded(docID) == false))
            throw new InvalidOperationException("reader.IsLoaded(docID)==false");
        while (docID < toDocID)
        {
            AddAllDocVectors(reader[docID++], mergeState);
        }
    }

    public override int Merge(MergeState mergeState)
    {
        int numReaders = mergeState.termVectorsReaders.Length;
        MatchingReaders matchingReaders = new MatchingReaders(mergeState);
        IList<CompressingTermVectorsSub> subs = new List<CompressingTermVectorsSub>(numReaders);
        for (int i = 0; i < numReaders; i++)
        {
            TermVectorsReader reader = mergeState.termVectorsReaders[i];
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.oneMerge);
            }

            bool bulkMerge = CanPerformBulkMerge(mergeState, matchingReaders, i);
            subs.Add(new CompressingTermVectorsSub(mergeState, bulkMerge, i));
        }

        int docCount = 0;
        DocIDMerger<CompressingTermVectorsSub> docIDMerger = DocIDMerger<CompressingTermVectorsSub>.Of(subs, mergeState.needsIndexSort);
        CompressingTermVectorsSub sub = docIDMerger.Next();
        while (sub != null)
        {
            if (Asserts.Enabled && !(sub.mappedDocID == docCount))
                throw new InvalidOperationException(sub.mappedDocID + " != " + docCount);
            if (sub.canPerformBulkMerge)
            {
                int fromDocID = sub.docID;
                int toDocID = fromDocID;
                CompressingTermVectorsSub current = sub;
                while ((sub = docIDMerger.Next()) == current)
                {
                    ++toDocID;
                    if (Asserts.Enabled && !(sub.docID == toDocID))
                        throw new InvalidOperationException("sub.docID==toDocID");
                }

                // exclusive bound
                ++toDocID;
                CopyChunks(mergeState, current, fromDocID, toDocID);
                docCount += toDocID - fromDocID;
            }
            else
            {
                TermVectorsReader reader = mergeState.termVectorsReaders[sub.readerIndex];
                Fields vectors = reader != null ? reader[sub.docID] : null;
                AddAllDocVectors(vectors, mergeState);
                ++docCount;
                sub = docIDMerger.Next();
            }
        }

        Finish(docCount);
        return docCount;
    }

    /// <summary>
    /// Returns true if we should recompress this reader, even though we could bulk merge compressed
    /// data
    /// 
    /// <p>The last chunk written for a segment is typically incomplete, so without recompressing, in
    /// some worst-case situations (e.g. frequent reopen with tiny flushes), over time the compression
    /// ratio can degrade. This is a safety switch.
    /// </summary>
    internal bool TooDirty(Lucene90CompressingTermVectorsReader candidate)
    {
        // A segment is considered dirty only if it has enough dirty docs to make a full block
        // AND more than 1% blocks are dirty.
        return candidate.GetNumDirtyDocs() > maxDocsPerChunk && candidate.GetNumDirtyChunks() * 100 > candidate.GetNumChunks();
    }

    private bool CanPerformBulkMerge(MergeState mergeState, MatchingReaders matchingReaders, int readerIndex)
    {
        if (mergeState.termVectorsReaders[readerIndex] is Lucene90CompressingTermVectorsReader reader)
        {
            return BULK_MERGE_ENABLED && matchingReaders.matchingReaders[readerIndex] && reader.GetCompressionMode() == compressionMode && reader.GetChunkSize() == chunkSize && reader.GetVersion() == VERSION_CURRENT && reader.GetPackedIntsVersion() == PackedInts.VERSION_CURRENT && mergeState.liveDocs[readerIndex] == null && !TooDirty(reader);
        }

        return false;
    }

    private class CompressingTermVectorsSub : DocIDMerger<CompressingTermVectorsSub>.Sub
    {
        internal readonly int maxDoc;
        internal readonly int readerIndex;
        internal readonly bool canPerformBulkMerge;
        internal int docID = -1;
        internal CompressingTermVectorsSub(MergeState mergeState, bool canPerformBulkMerge, int readerIndex) : base(mergeState.docMaps[readerIndex])
        {
            this.maxDoc = mergeState.maxDocs[readerIndex];
            this.readerIndex = readerIndex;
            this.canPerformBulkMerge = canPerformBulkMerge;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == maxDoc)
            {
                return NO_MORE_DOCS;
            }
            else
            {
                return docID;
            }
        }
    }

    public override long RamBytesUsed()
    {
        return positionsBuf.Length + startOffsetsBuf.Length + lengthsBuf.Length + payloadLengthsBuf.Length + termSuffixes.RamBytesUsed() + payloadBytes.RamBytesUsed() + lastTerm.bytes.Length + scratchBuffer.RamBytesUsed();
    }

    public ICollection<Accountable> GetChildResources()
    {
        return ListUtils.Of<Accountable>(termSuffixes, payloadBytes);
    }
}
