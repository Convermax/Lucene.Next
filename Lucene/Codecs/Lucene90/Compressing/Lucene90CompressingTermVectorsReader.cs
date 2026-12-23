using static Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingTermVectorsWriter;
using Lucene.Codecs;
using Lucene.Codecs.Compressing;
using Lucene.Index;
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
using System.Collections;

namespace Lucene.Codecs.Lucene90.Compressing;
public sealed class Lucene90CompressingTermVectorsReader : TermVectorsReader
{
    private static readonly int PREFETCH_CACHE_SIZE = 1 << 4;
    private static readonly int PREFETCH_CACHE_MASK = PREFETCH_CACHE_SIZE - 1;
    private readonly FieldInfos fieldInfos;
    internal readonly FieldsIndex indexReader;
    internal readonly IndexInput vectorsStream;
    private readonly int version;
    private readonly int packedIntsVersion;
    private readonly CompressionMode compressionMode;
    private readonly Decompressor decompressor;
    private readonly int chunkSize;
    private readonly int numDocs;
    private bool closed;
    private readonly BlockPackedReaderIterator reader;
    // number of written blocks
    private readonly long numChunks;
    // number of incomplete compressed blocks written
    private readonly long numDirtyChunks;
    // cumulative number of docs in incomplete chunks
    private readonly long numDirtyDocs;
    // end of the data section
    private readonly long maxPointer;
    private BlockState blockState = new BlockState(-1, -1, 0);
    // Cache of recently prefetched block IDs. This helps reduce chances of prefetching the same block
    // multiple times, which is otherwise likely due to index sorting or recursive graph bisection
    // clustering similar documents together. NOTE: this cache must be small since it's fully scanned.
    private readonly long[] prefetchedBlockIDCache;
    private int prefetchedBlockIDCacheIndex;
    // used by clone
    private Lucene90CompressingTermVectorsReader(Lucene90CompressingTermVectorsReader reader)
    {
        this.fieldInfos = reader.fieldInfos;
        this.vectorsStream = reader.vectorsStream.Clone();
        this.indexReader = reader.indexReader.Clone();
        this.packedIntsVersion = reader.packedIntsVersion;
        this.compressionMode = reader.compressionMode;
        this.decompressor = reader.decompressor.Clone();
        this.chunkSize = reader.chunkSize;
        this.numDocs = reader.numDocs;
        this.reader = new BlockPackedReaderIterator(vectorsStream, packedIntsVersion, PACKED_BLOCK_SIZE, 0);
        this.version = reader.version;
        this.numChunks = reader.numChunks;
        this.numDirtyChunks = reader.numDirtyChunks;
        this.numDirtyDocs = reader.numDirtyDocs;
        this.maxPointer = reader.maxPointer;
        this.prefetchedBlockIDCache = new long[PREFETCH_CACHE_SIZE];
        DummyArrays.Fill(prefetchedBlockIDCache, -1);
        this.closed = false;
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90CompressingTermVectorsReader(Lucene.Store.Directory d, Lucene.Index.SegmentInfo si, string segmentSuffix, FieldInfos fn, Lucene.Store.IOContext context, string formatName, CompressionMode compressionMode)
    {
        this.compressionMode = compressionMode;
        string segment = si.name;
        fieldInfos = fn;
        numDocs = si.MaxDoc();
        Lucene.Store.ChecksumIndexInput metaIn = null;
        try
        {
            // Open the data file
            string vectorsStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, VECTORS_EXTENSION);
            vectorsStream = d.OpenInput(vectorsStreamFN, context.OverrideHints(FileTypeHint.DATA, DataAccessHint.RANDOM, NoReuseHint.INSTANCE));
            version = CodecUtil.CheckIndexHeader(vectorsStream, formatName, VERSION_START, VERSION_CURRENT, si.GetId(), segmentSuffix);
            if (Asserts.Enabled && !(CodecUtil.IndexHeaderLength(formatName, segmentSuffix) == vectorsStream.GetFilePointer()))
                throw new InvalidOperationException("CodecUtil.IndexHeaderLength(formatName,segmentSuffix)==vectorsStream.GetFilePointer()");
            string metaStreamFN = IndexFileNames.SegmentFileName(segment, segmentSuffix, VECTORS_META_EXTENSION);
            metaIn = d.OpenChecksumInput(metaStreamFN);
            CodecUtil.CheckIndexHeader(metaIn, VECTORS_INDEX_CODEC_NAME + "Meta", META_VERSION_START, version, si.GetId(), segmentSuffix);
            packedIntsVersion = metaIn.ReadVInt();
            chunkSize = metaIn.ReadVInt();
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(vectorsStream);
            FieldsIndexReader fieldsIndexReader = new FieldsIndexReader(d, si.name, segmentSuffix, VECTORS_INDEX_EXTENSION, VECTORS_INDEX_CODEC_NAME, si.GetId(), metaIn, context);
            this.indexReader = fieldsIndexReader;
            this.maxPointer = fieldsIndexReader.GetMaxPointer();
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

            decompressor = compressionMode.NewDecompressor();
            this.reader = new BlockPackedReaderIterator(vectorsStream, packedIntsVersion, PACKED_BLOCK_SIZE, 0);
            CodecUtil.CheckFooter(metaIn, null);
            metaIn.Dispose();
            this.prefetchedBlockIDCache = new long[PREFETCH_CACHE_SIZE];
            DummyArrays.Fill(prefetchedBlockIDCache, -1);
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

    internal CompressionMode GetCompressionMode()
    {
        return compressionMode;
    }

    internal int GetChunkSize()
    {
        return chunkSize;
    }

    internal int GetPackedIntsVersion()
    {
        return packedIntsVersion;
    }

    internal int GetVersion()
    {
        return version;
    }

    internal FieldsIndex GetIndexReader()
    {
        return indexReader;
    }

    internal IndexInput GetVectorsStream()
    {
        return vectorsStream;
    }

    internal long GetMaxPointer()
    {
        return maxPointer;
    }

    internal long GetNumDirtyDocs()
    {
        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("getNumDirtyDocs should only ever get called when the reader is on the current version");
        }

        if (Asserts.Enabled && !(numDirtyDocs >= 0))
            throw new InvalidOperationException("numDirtyDocs>=0");
        return numDirtyDocs;
    }

    internal long GetNumDirtyChunks()
    {
        if (version != VERSION_CURRENT)
        {
            throw new InvalidOperationException("getNumDirtyChunks should only ever get called when the reader is on the current version");
        }

        if (Asserts.Enabled && !(numDirtyChunks >= 0))
            throw new InvalidOperationException("numDirtyChunks>=0");
        return numDirtyChunks;
    }

    internal long GetNumChunks()
    {
        if (version != VERSION_CURRENT)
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

    /// <summary>
    /// </summary>
    /// <exception cref = "AlreadyClosedException">if this TermVectorsReader is closed</exception>
    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this FieldsReader is closed");
        }
    }

    public override void Dispose()
    {
        if (!closed)
        {
            IOUtils.Dispose(indexReader, vectorsStream);
            closed = true;
        }
    }

    public override TermVectorsReader Clone()
    {
        return new Lucene90CompressingTermVectorsReader(this);
    }

    public override TermVectorsReader GetMergeInstance()
    {
        return new Lucene90CompressingTermVectorsReader(this);
    }

    private static RandomAccessInput Slice(IndexInput @in)
    {
        int length = @in.ReadVInt();
        byte[] bytes = new byte[length];
        @in.ReadBytes(bytes, 0, length);
        return new ByteBuffersDataInput(Collections.SingletonList(Special.ByteBuffer.Wrap(bytes)));
    }

    /// <summary>
    /// Checks if a given docID was loaded in the current block state.
    /// </summary>
    internal bool IsLoaded(int docID)
    {
        return blockState.docBase <= docID && docID < blockState.docBase + blockState.chunkDocs;
    }

    private record BlockState(long startPointer, int docBase, int chunkDocs)
    {
    }

    private long decompressedStartPointer = -1;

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
        vectorsStream.Prefetch(blockStartPointer, blockLength);
        prefetchedBlockIDCache[prefetchedBlockIDCacheIndex++ & PREFETCH_CACHE_MASK] = blockID;
    }

    public override Fields Get(int doc)
    {
        EnsureOpen();
        // seek to the right place
        long startPointer;
        if (IsLoaded(doc))
        {
            // avoid searching the start pointer
            startPointer = blockState.startPointer;
        }
        else
        {
            startPointer = indexReader.GetStartPointer(doc);
        }

        vectorsStream.Seek(startPointer);
        // decode
        // - docBase: first doc ID of the chunk
        // - chunkDocs: number of docs of the chunk
        int docBase = vectorsStream.ReadVInt();
        int chunkDocs = vectorsStream.ReadVInt() >>> 1;
        if (doc < docBase || doc >= docBase + chunkDocs || docBase + chunkDocs > numDocs)
        {
            throw new Lucene.Index.CorruptIndexException("docBase=" + docBase + ",chunkDocs=" + chunkDocs + ",doc=" + doc, vectorsStream);
        }

        this.blockState = new BlockState(startPointer, docBase, chunkDocs);
        // number of fields to skip
        int skip;
        // number of fields of the document we're looking for
        int numFields;
        // total number of fields of the chunk (sum for all docs)
        int totalFields;
        if (chunkDocs == 1)
        {
            skip = 0;
            numFields = totalFields = vectorsStream.ReadVInt();
        }
        else
        {
            reader.Reset(vectorsStream, chunkDocs);
            int sum = 0;
            for (int i = docBase; i < doc; ++i)
            {
                sum += (int)reader.Next();
            }

            skip = sum;
            numFields = (int)(reader.Next());
            sum += numFields;
            for (int i = doc + 1; i < docBase + chunkDocs; ++i)
            {
                sum += (int)reader.Next();
            }

            totalFields = sum;
        }

        if (numFields == 0)
        {
            // no vectors
            return null;
        }

        // read field numbers that have term vectors
        int[] fieldNums;
        {
            int token = vectorsStream.ReadByte() & 0xFF;
            // means no term vectors, cannot happen since we checked for numFields == 0
            if (Asserts.Enabled && !(token != 0))
                throw new InvalidOperationException("token!=0");
            int bitsPerFieldNum = token & 0x1F;
            int totalDistinctFields = token >>> 5;
            if (totalDistinctFields == 0x07)
            {
                totalDistinctFields += vectorsStream.ReadVInt();
            }

            ++totalDistinctFields;
            PackedInts.ReaderIterator it = PackedInts.GetReaderIteratorNoHeader(vectorsStream, PackedInts.Format.PACKED, packedIntsVersion, totalDistinctFields, bitsPerFieldNum, 1);
            fieldNums = new int[totalDistinctFields];
            for (int i = 0; i < totalDistinctFields; ++i)
            {
                fieldNums[i] = (int)(it.Next());
            }
        }

        // read field numbers and flags
        int[] fieldNumOffs = new int[numFields];
        Lucene.Util.LongValues flags;
        {
            int bitsPerOff = DirectWriter.BitsRequired(fieldNums.Length - 1);
            Lucene.Util.LongValues allFieldNumOffs = DirectReader.GetInstance(Slice(vectorsStream), bitsPerOff);
            int flagsFormat = vectorsStream.ReadVInt();
            switch (flagsFormat)
            {
                case 0:
                    Lucene.Util.LongValues fieldFlagsInst = DirectReader.GetInstance(Slice(vectorsStream), FLAGS_BITS);
                    ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
                    DirectWriter writer = DirectWriter.GetInstance(@out, totalFields, FLAGS_BITS);
                    for (int i = 0; i < totalFields; ++i)
                    {
                        int fieldNumOff = (int)(allFieldNumOffs[i]);
                        if (Asserts.Enabled && !(fieldNumOff >= 0 && fieldNumOff < fieldNums.Length))
                            throw new InvalidOperationException("fieldNumOff>=0&&fieldNumOff<fieldNums.length");
                        writer.Add(fieldFlagsInst[fieldNumOff]);
                    }

                    writer.Finish();
                    flags = DirectReader.GetInstance(@out.ToDataInput(), FLAGS_BITS);
                    break;
                    
                case 1:
                    flags = DirectReader.GetInstance(Slice(vectorsStream), FLAGS_BITS);
                    break;
                default:
                    throw new InvalidOperationException("Unknown flags format: " + flagsFormat + " in " + vectorsStream);
                    break;
            }

            for (int i = 0; i < numFields; ++i)
            {
                fieldNumOffs[i] = (int)(allFieldNumOffs[skip + i]);
            }
        }

        // number of terms per field for all fields
        Lucene.Util.LongValues numTerms;
        int totalTerms;
        {
            int bitsRequired = vectorsStream.ReadVInt();
            numTerms = DirectReader.GetInstance(Slice(vectorsStream), bitsRequired);
            int sum = 0;
            for (int i = 0; i < totalFields; ++i)
            {
                sum += (int)numTerms[i];
            }

            totalTerms = sum;
        }

        // term lengths
        int docOff = 0, docLen = 0, totalLen;
        int[] fieldLengths = new int[numFields];
        int[][] prefixLengths = new int[numFields][];
        int[][] suffixLengths = new int[numFields][];
        {
            reader.Reset(vectorsStream, totalTerms);
            // skip
            int toSkip = 0;
            for (int i = 0; i < skip; ++i)
            {
                toSkip += (int)numTerms[i];
            }

            reader.Skip(toSkip);
            // read prefix lengths
            for (int i = 0; i < numFields; ++i)
            {
                int termCount = (int)(numTerms[skip + i]);
                int[] fieldPrefixLengths = new int[termCount];
                prefixLengths[i] = fieldPrefixLengths;
                for (int j = 0; j < termCount;)
                {
                    LongsRef next = reader.Next(termCount - j);
                    for (int k = 0; k < next.length; ++k)
                    {
                        fieldPrefixLengths[j++] = (int)(next.longs[next.offset + k]);
                    }
                }
            }

            reader.Skip(totalTerms - reader.Ord());
            reader.Reset(vectorsStream, totalTerms);
            // skip
            toSkip = 0;
            for (int i = 0; i < skip; ++i)
            {
                for (int j = 0; j < numTerms[i]; ++j)
                {
                    docOff += (int)reader.Next();
                }
            }

            for (int i = 0; i < numFields; ++i)
            {
                int termCount = (int)(numTerms[skip + i]);
                int[] fieldSuffixLengths = new int[termCount];
                suffixLengths[i] = fieldSuffixLengths;
                for (int j = 0; j < termCount;)
                {
                    LongsRef next = reader.Next(termCount - j);
                    for (int k = 0; k < next.length; ++k)
                    {
                        fieldSuffixLengths[j++] = (int)(next.longs[next.offset + k]);
                    }
                }

                fieldLengths[i] = Sum(suffixLengths[i]);
                docLen += fieldLengths[i];
            }

            totalLen = docOff + docLen;
            for (int i = skip + numFields; i < totalFields; ++i)
            {
                for (int j = 0; j < numTerms[i]; ++j)
                {
                    totalLen += (int)reader.Next();
                }
            }
        }

        // term freqs
        int[] termFreqs = new int[totalTerms];
        {
            reader.Reset(vectorsStream, totalTerms);
            for (int i = 0; i < totalTerms;)
            {
                LongsRef next = reader.Next(totalTerms - i);
                for (int k = 0; k < next.length; ++k)
                {
                    termFreqs[i++] = 1 + (int)(next.longs[next.offset + k]);
                }
            }
        }

        // total number of positions, offsets and payloads
        int totalPositions = 0, totalOffsets = 0, totalPayloads = 0;
        for (int i = 0, termIndex = 0; i < totalFields; ++i)
        {
            int f = (int)(flags[i]);
            int termCount = (int)(numTerms[i]);
            for (int j = 0; j < termCount; ++j)
            {
                int freq = termFreqs[termIndex++];
                if ((f & POSITIONS) != 0)
                {
                    totalPositions += freq;
                }

                if ((f & OFFSETS) != 0)
                {
                    totalOffsets += freq;
                }

                if ((f & PAYLOADS) != 0)
                {
                    totalPayloads += freq;
                }
            }

            if (Asserts.Enabled && !(i != totalFields - 1 || termIndex == totalTerms))
                throw new InvalidOperationException(termIndex + " " + totalTerms);
        }

        int[][] positionIndex = PositionIndex(skip, numFields, numTerms, termFreqs);
        int[][] positions, startOffsets, lengths;
        if (totalPositions > 0)
        {
            positions = ReadPositions(skip, numFields, flags, numTerms, termFreqs, POSITIONS, totalPositions, positionIndex);
        }
        else
        {
            positions = new int[numFields][];
        }

        if (totalOffsets > 0)
        {
            // average number of chars per term
            float[] charsPerTerm = new float[fieldNums.Length];
            for (int i = 0; i < charsPerTerm.Length; ++i)
            {
                charsPerTerm[i] = FloatUtils.IntBitsToFloat(vectorsStream.ReadInt());
            }

            startOffsets = ReadPositions(skip, numFields, flags, numTerms, termFreqs, OFFSETS, totalOffsets, positionIndex);
            lengths = ReadPositions(skip, numFields, flags, numTerms, termFreqs, OFFSETS, totalOffsets, positionIndex);
            for (int i = 0; i < numFields; ++i)
            {
                int[] fStartOffsets = startOffsets[i];
                int[] fPositions = positions[i];
                // patch offsets from positions
                if (fStartOffsets != null && fPositions != null)
                {
                    float fieldCharsPerTerm = charsPerTerm[fieldNumOffs[i]];
                    for (int j = 0; j < startOffsets[i].Length; ++j)
                    {
                        fStartOffsets[j] += (int)((fieldCharsPerTerm * fPositions[j]));
                    }
                }

                if (fStartOffsets != null)
                {
                    int[] fPrefixLengths = prefixLengths[i];
                    int[] fSuffixLengths = suffixLengths[i];
                    int[] fLengths = lengths[i];
                    for (int j = 0, end = (int)(numTerms[skip + i]); j < end; ++j)
                    {
                        // delta-decode start offsets and  patch lengths using term lengths
                        int termLength = fPrefixLengths[j] + fSuffixLengths[j];
                        lengths[i][positionIndex[i][j]] += termLength;
                        for (int k = positionIndex[i][j] + 1; k < positionIndex[i][j + 1]; ++k)
                        {
                            fStartOffsets[k] += fStartOffsets[k - 1];
                            fLengths[k] += termLength;
                        }
                    }
                }
            }
        }
        else
        {
            startOffsets = lengths = new int[numFields][];
        }

        if (totalPositions > 0)
        {
            // delta-decode positions
            for (int i = 0; i < numFields; ++i)
            {
                int[] fPositions = positions[i];
                int[] fpositionIndex = positionIndex[i];
                if (fPositions != null)
                {
                    for (int j = 0, end = (int)(numTerms[skip + i]); j < end; ++j)
                    {
                        // delta-decode start offsets
                        for (int k = fpositionIndex[j] + 1; k < fpositionIndex[j + 1]; ++k)
                        {
                            fPositions[k] += fPositions[k - 1];
                        }
                    }
                }
            }
        }

        // payload lengths
        int[][] payloadIndex = new int[numFields][];
        int totalPayloadLength = 0;
        int payloadOff = 0;
        int payloadLen = 0;
        if (totalPayloads > 0)
        {
            reader.Reset(vectorsStream, totalPayloads);
            // skip
            int termIndex = 0;
            for (int i = 0; i < skip; ++i)
            {
                int f = (int)(flags[i]);
                int termCount = (int)(numTerms[i]);
                if ((f & PAYLOADS) != 0)
                {
                    for (int j = 0; j < termCount; ++j)
                    {
                        int freq = termFreqs[termIndex + j];
                        for (int k = 0; k < freq; ++k)
                        {
                            int l = (int)(reader.Next());
                            payloadOff += l;
                        }
                    }
                }

                termIndex += termCount;
            }

            totalPayloadLength = payloadOff;
            // read doc payload lengths
            for (int i = 0; i < numFields; ++i)
            {
                int f = (int)(flags[skip + i]);
                int termCount = (int)(numTerms[skip + i]);
                if ((f & PAYLOADS) != 0)
                {
                    int totalFreq = positionIndex[i][termCount];
                    payloadIndex[i] = new int[totalFreq + 1];
                    int posIdx = 0;
                    payloadIndex[i][posIdx] = payloadLen;
                    for (int j = 0; j < termCount; ++j)
                    {
                        int freq = termFreqs[termIndex + j];
                        for (int k = 0; k < freq; ++k)
                        {
                            int payloadLength = (int)(reader.Next());
                            payloadLen += payloadLength;
                            payloadIndex[i][posIdx + 1] = payloadLen;
                            ++posIdx;
                        }
                    }

                    if (Asserts.Enabled && !(posIdx == totalFreq))
                        throw new InvalidOperationException("posIdx==totalFreq");
                }

                termIndex += termCount;
            }

            totalPayloadLength += payloadLen;
            for (int i = skip + numFields; i < totalFields; ++i)
            {
                int f = (int)(flags[i]);
                int termCount = (int)(numTerms[i]);
                if ((f & PAYLOADS) != 0)
                {
                    for (int j = 0; j < termCount; ++j)
                    {
                        int freq = termFreqs[termIndex + j];
                        for (int k = 0; k < freq; ++k)
                        {
                            totalPayloadLength += (int)reader.Next();
                        }
                    }
                }

                termIndex += termCount;
            }

            if (Asserts.Enabled && !(termIndex == totalTerms))
                throw new InvalidOperationException(termIndex + " " + totalTerms);
        }

        // decompress data
        BytesRef suffixBytes = new BytesRef();
        bool reuseIfPossible = startPointer == decompressedStartPointer;
        decompressedStartPointer = -1;
        decompressor.Decompress(vectorsStream, totalLen + totalPayloadLength, docOff + payloadOff, docLen + payloadLen, suffixBytes, reuseIfPossible);
        if (docLen + payloadLen > 0)
        {
            decompressedStartPointer = startPointer;
        }

        suffixBytes.length = docLen;
        BytesRef payloadBytes = new BytesRef(suffixBytes.bytes, suffixBytes.offset + docLen, payloadLen);
        int[] fieldFlags = new int[numFields];
        for (int i = 0; i < numFields; ++i)
        {
            fieldFlags[i] = (int)(flags[skip + i]);
        }

        int[] fieldNumTerms = new int[numFields];
        for (int i = 0; i < numFields; ++i)
        {
            fieldNumTerms[i] = (int)(numTerms[skip + i]);
        }

        int[][] fieldTermFreqs = new int[numFields][];
        {
            int termIdx = 0;
            for (int i = 0; i < skip; ++i)
            {
                termIdx += (int)numTerms[i];
            }

            for (int i = 0; i < numFields; ++i)
            {
                int termCount = (int)(numTerms[skip + i]);
                fieldTermFreqs[i] = new int[termCount];
                for (int j = 0; j < termCount; ++j)
                {
                    fieldTermFreqs[i][j] = termFreqs[termIdx++];
                }
            }
        }

        if (Asserts.Enabled && !(Sum(fieldLengths) == docLen))
            throw new InvalidOperationException(Sum(fieldLengths) + " != " + docLen);
        return new TVFields(fieldNums, fieldFlags, fieldNumOffs, fieldNumTerms, fieldLengths, prefixLengths, suffixLengths, fieldTermFreqs, positionIndex, positions, startOffsets, lengths, payloadBytes, payloadIndex, suffixBytes, this);
    }

    // field -> term index -> position index
    private int[][] PositionIndex(int skip, int numFields, Lucene.Util.LongValues numTerms, int[] termFreqs)
    {
        int[][] positionIndex = new int[numFields][];
        int termIndex = 0;
        for (int i = 0; i < skip; ++i)
        {
            int termCount = (int)(numTerms[i]);
            termIndex += termCount;
        }

        for (int i = 0; i < numFields; ++i)
        {
            int termCount = (int)(numTerms[skip + i]);
            positionIndex[i] = new int[termCount + 1];
            for (int j = 0; j < termCount; ++j)
            {
                int freq = termFreqs[termIndex + j];
                positionIndex[i][j + 1] = positionIndex[i][j] + freq;
            }

            termIndex += termCount;
        }

        return positionIndex;
    }

    private int[][] ReadPositions(int skip, int numFields, Lucene.Util.LongValues flags, Lucene.Util.LongValues numTerms, int[] termFreqs, int flag, int totalPositions, int[][] positionIndex)
    {
        int[][] positions = new int[numFields][];
        reader.Reset(vectorsStream, totalPositions);
        // skip
        int toSkip = 0;
        int termIndex = 0;
        for (int i = 0; i < skip; ++i)
        {
            int f = (int)(flags[i]);
            int termCount = (int)(numTerms[i]);
            if ((f & flag) != 0)
            {
                for (int j = 0; j < termCount; ++j)
                {
                    int freq = termFreqs[termIndex + j];
                    toSkip += freq;
                }
            }

            termIndex += termCount;
        }

        reader.Skip(toSkip);
        // read doc positions
        for (int i = 0; i < numFields; ++i)
        {
            int f = (int)(flags[skip + i]);
            int termCount = (int)(numTerms[skip + i]);
            if ((f & flag) != 0)
            {
                int totalFreq = positionIndex[i][termCount];
                int[] fieldPositions = new int[totalFreq];
                positions[i] = fieldPositions;
                for (int j = 0; j < totalFreq;)
                {
                    LongsRef nextPositions = reader.Next(totalFreq - j);
                    for (int k = 0; k < nextPositions.length; ++k)
                    {
                        fieldPositions[j++] = (int)(nextPositions.longs[nextPositions.offset + k]);
                    }
                }
            }

            termIndex += termCount;
        }

        reader.Skip(totalPositions - reader.Ord());
        return positions;
    }

    private class TVFields : Fields
    {
        private readonly int[] fieldNums, fieldFlags, fieldNumOffs, numTerms, fieldLengths;
        private readonly int[][] prefixLengths, suffixLengths, termFreqs, positionIndex, positions, startOffsets, lengths, payloadIndex;
        private readonly BytesRef suffixBytes, payloadBytes;
        public TVFields(int[] fieldNums, int[] fieldFlags, int[] fieldNumOffs, int[] numTerms, int[] fieldLengths, int[][] prefixLengths, int[][] suffixLengths, int[][] termFreqs, int[][] positionIndex, int[][] positions, int[][] startOffsets, int[][] lengths, BytesRef payloadBytes, int[][] payloadIndex, BytesRef suffixBytes, Lucene90CompressingTermVectorsReader pclass)
        {
            this.pclass = pclass;
            this.fieldNums = fieldNums;
            this.fieldFlags = fieldFlags;
            this.fieldNumOffs = fieldNumOffs;
            this.numTerms = numTerms;
            this.fieldLengths = fieldLengths;
            this.prefixLengths = prefixLengths;
            this.suffixLengths = suffixLengths;
            this.termFreqs = termFreqs;
            this.positionIndex = positionIndex;
            this.positions = positions;
            this.startOffsets = startOffsets;
            this.lengths = lengths;
            this.payloadBytes = payloadBytes;
            this.payloadIndex = payloadIndex;
            this.suffixBytes = suffixBytes;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return new AnonymousIEnumerator(this);
        }

        private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<string>
        {
            internal int i = 0;
            public override bool HasNext()
            {
                return i < this.pclass.fieldNumOffs.Length;
            }

            public override string Next()
            {
                if (!HasNext())
                {
                    throw new NoSuchElementException();
                }

                int fieldNum = this.pclass.fieldNums[this.pclass.fieldNumOffs[i++]];
                return this.pclass.pclass.fieldInfos.FieldInfo(fieldNum).name;
            }

            public void Remove()
            {
                throw new NotSupportedException();
            }

            private readonly TVFields pclass;
            public AnonymousIEnumerator(TVFields pclass)
            {
                this.pclass = pclass;
            }
        }

        public override Terms Terms(string field)
        {
            FieldInfo fieldInfo = this.pclass.fieldInfos.FieldInfo(field);
            if (fieldInfo == null)
            {
                return null;
            }

            int idx = -1;
            for (int i = 0; i < fieldNumOffs.Length; ++i)
            {
                if (fieldNums[fieldNumOffs[i]] == fieldInfo.number)
                {
                    idx = i;
                    break;
                }
            }

            if (idx == -1 || numTerms[idx] == 0)
            {
                // no term
                return null;
            }

            int fieldOff = 0, fieldLen = -1;
            for (int i = 0; i < fieldNumOffs.Length; ++i)
            {
                if (i < idx)
                {
                    fieldOff += fieldLengths[i];
                }
                else
                {
                    fieldLen = fieldLengths[i];
                    break;
                }
            }

            if (Asserts.Enabled && !(fieldLen >= 0))
                throw new InvalidOperationException("fieldLen>=0");
            return new TVTerms(numTerms[idx], fieldFlags[idx], prefixLengths[idx], suffixLengths[idx], termFreqs[idx], positionIndex[idx], positions[idx], startOffsets[idx], lengths[idx], payloadIndex[idx], payloadBytes, new BytesRef(suffixBytes.bytes, suffixBytes.offset + fieldOff, fieldLen));
        }

        public override int Size()
        {
            return fieldNumOffs.Length;
        }

        private readonly Lucene90CompressingTermVectorsReader pclass;
    }

    private class TVTerms : Terms
    {
        private readonly int numTerms, flags;
        private readonly long totalTermFreq;
        private readonly int[] prefixLengths, suffixLengths, termFreqs, positionIndex, positions, startOffsets, lengths, payloadIndex;
        private readonly BytesRef termBytes, payloadBytes;
        internal TVTerms(int numTerms, int flags, int[] prefixLengths, int[] suffixLengths, int[] termFreqs, int[] positionIndex, int[] positions, int[] startOffsets, int[] lengths, int[] payloadIndex, BytesRef payloadBytes, BytesRef termBytes)
        {
            this.numTerms = numTerms;
            this.flags = flags;
            this.prefixLengths = prefixLengths;
            this.suffixLengths = suffixLengths;
            this.termFreqs = termFreqs;
            this.positionIndex = positionIndex;
            this.positions = positions;
            this.startOffsets = startOffsets;
            this.lengths = lengths;
            this.payloadIndex = payloadIndex;
            this.payloadBytes = payloadBytes;
            this.termBytes = termBytes;
            long ttf = 0;
            foreach (int tf in termFreqs)
            {
                ttf += tf;
            }

            this.totalTermFreq = ttf;
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            TVTermsEnum termsEnum = new TVTermsEnum();
            termsEnum.Reset(numTerms, flags, prefixLengths, suffixLengths, termFreqs, positionIndex, positions, startOffsets, lengths, payloadIndex, payloadBytes, new ByteArrayDataInput(termBytes.bytes, termBytes.offset, termBytes.length));
            return termsEnum;
        }

        public override long Size()
        {
            return numTerms;
        }

        public override long GetSumTotalTermFreq()
        {
            return totalTermFreq;
        }

        public override long GetSumDocFreq()
        {
            return numTerms;
        }

        public override int GetDocCount()
        {
            return 1;
        }

        public override bool HasFreqs()
        {
            return true;
        }

        public override bool HasOffsets()
        {
            return (flags & OFFSETS) != 0;
        }

        public override bool HasPositions()
        {
            return (flags & POSITIONS) != 0;
        }

        public override bool HasPayloads()
        {
            return (flags & PAYLOADS) != 0;
        }
    }

    private class TVTermsEnum : BaseTermsEnum
    {
        private int numTerms, startPos, ord;
        private int[] prefixLengths, suffixLengths, termFreqs, positionIndex, positions, startOffsets, lengths, payloadIndex;
        private ByteArrayDataInput @in;
        private BytesRef payloads;
        private readonly BytesRef term;
        internal TVTermsEnum()
        {
            term = new BytesRef(16);
        }

        internal virtual void Reset(int numTerms, int flags, int[] prefixLengths, int[] suffixLengths, int[] termFreqs, int[] positionIndex, int[] positions, int[] startOffsets, int[] lengths, int[] payloadIndex, BytesRef payloads, ByteArrayDataInput @in)
        {
            this.numTerms = numTerms;
            this.prefixLengths = prefixLengths;
            this.suffixLengths = suffixLengths;
            this.termFreqs = termFreqs;
            this.positionIndex = positionIndex;
            this.positions = positions;
            this.startOffsets = startOffsets;
            this.lengths = lengths;
            this.payloadIndex = payloadIndex;
            this.payloads = payloads;
            this.@in = @in;
            startPos = @in.GetPosition();
            Reset();
        }

        internal virtual void Reset()
        {
            term.length = 0;
            @in.SetPosition(startPos);
            ord = -1;
        }

        public override BytesRef Next()
        {
            if (ord == numTerms - 1)
            {
                return null;
            }
            else
            {
                if (Asserts.Enabled && !(ord < numTerms))
                    throw new InvalidOperationException("ord<numTerms");
                ++ord;
            }

            // read term
            term.offset = 0;
            term.length = prefixLengths[ord] + suffixLengths[ord];
            if (term.length > term.bytes.Length)
            {
                term.bytes = ArrayUtil.Grow(term.bytes, term.length);
            }

            @in.ReadBytes(term.bytes, prefixLengths[ord], suffixLengths[ord]);
            return term;
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            if (ord < numTerms && ord >= 0)
            {
                int cmp = Term().CompareTo(text);
                if (cmp == 0)
                {
                    return SeekStatus.FOUND;
                }
                else if (cmp > 0)
                {
                    Reset();
                }
            }

            // linear scan
            while (true)
            {
                BytesRef term = Next();
                if (term == null)
                {
                    return SeekStatus.END;
                }

                int cmp = term.CompareTo(text);
                if (cmp > 0)
                {
                    return SeekStatus.NOT_FOUND;
                }
                else if (cmp == 0)
                {
                    return SeekStatus.FOUND;
                }
            }
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override BytesRef Term()
        {
            return term;
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            return 1;
        }

        public override long TotalTermFreq()
        {
            return termFreqs[ord];
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            TVPostingsEnum docsEnum;
            if (reuse != null && reuse is TVPostingsEnum tvpe)
            {
                docsEnum = tvpe;
            }
            else
            {
                docsEnum = new TVPostingsEnum();
            }

            docsEnum.Reset(termFreqs[ord], positionIndex[ord], positions, startOffsets, lengths, payloads, payloadIndex);
            return docsEnum;
        }

        public override ImpactsEnum Impacts(int flags)
        {
            PostingsEnum @delegate = Postings(null, PostingsEnum.FREQS);
            return new SlowImpactsEnum(@delegate);
        }
    }

    private class TVPostingsEnum : PostingsEnum
    {
        private int doc = -1;
        private int termFreq;
        private int positionIndex;
        private int[] positions;
        private int[] startOffsets;
        private int[] lengths;
        private readonly BytesRef payload;
        private int[] payloadIndex;
        private int basePayloadOffset;
        private int i;
        internal TVPostingsEnum()
        {
            payload = new BytesRef();
        }

        public virtual void Reset(int freq, int positionIndex, int[] positions, int[] startOffsets, int[] lengths, BytesRef payloads, int[] payloadIndex)
        {
            this.termFreq = freq;
            this.positionIndex = positionIndex;
            this.positions = positions;
            this.startOffsets = startOffsets;
            this.lengths = lengths;
            this.basePayloadOffset = payloads.offset;
            this.payload.bytes = payloads.bytes;
            payload.offset = payload.length = 0;
            this.payloadIndex = payloadIndex;
            doc = i = -1;
        }

        private void CheckDoc()
        {
            if (doc == NO_MORE_DOCS)
            {
                throw new InvalidOperationException("DocsEnum exhausted");
            }
            else if (doc == -1)
            {
                throw new InvalidOperationException("DocsEnum not started");
            }
        }

        private void CheckPosition()
        {
            CheckDoc();
            if (i < 0)
            {
                throw new InvalidOperationException("Position enum not started");
            }
            else if (i >= termFreq)
            {
                throw new InvalidOperationException("Read past last position");
            }
        }

        public override int NextPosition()
        {
            if (doc != 0)
            {
                throw new InvalidOperationException();
            }
            else if (i >= termFreq - 1)
            {
                throw new InvalidOperationException("Read past last position");
            }

            ++i;
            if (payloadIndex != null)
            {
                payload.offset = basePayloadOffset + payloadIndex[positionIndex + i];
                payload.length = payloadIndex[positionIndex + i + 1] - payloadIndex[positionIndex + i];
            }

            if (positions == null)
            {
                return -1;
            }
            else
            {
                return positions[positionIndex + i];
            }
        }

        public override int StartOffset()
        {
            CheckPosition();
            if (startOffsets == null)
            {
                return -1;
            }
            else
            {
                return startOffsets[positionIndex + i];
            }
        }

        public override int EndOffset()
        {
            CheckPosition();
            if (startOffsets == null)
            {
                return -1;
            }
            else
            {
                return startOffsets[positionIndex + i] + lengths[positionIndex + i];
            }
        }

        public override BytesRef GetPayload()
        {
            CheckPosition();
            if (payloadIndex == null || payload.length == 0)
            {
                return null;
            }
            else
            {
                return payload;
            }
        }

        public override int Freq()
        {
            CheckDoc();
            return termFreq;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (doc == -1)
            {
                return (doc = 0);
            }
            else
            {
                return (doc = NO_MORE_DOCS);
            }
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return 1;
        }
    }

    private static int Sum(int[] arr)
    {
        int sum = 0;
        foreach (int el in arr)
        {
            sum += el;
        }

        return sum;
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        indexReader.CheckIntegrity(merge);
        CodecUtil.ChecksumEntireFile(vectorsStream, merge);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(mode=" + compressionMode + ",chunksize=" + chunkSize + ")";
    }

    public Lucene.Index.Fields this[int doc]
    {
        get
        {
            return Get(doc);
        }
    }
}