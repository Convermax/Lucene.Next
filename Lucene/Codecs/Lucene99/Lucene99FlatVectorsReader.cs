using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
using static Lucene.Store.IOContext;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsReader : FlatVectorsReader
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsFormat));
    private readonly IntObjectHashMap<FieldEntry> fields;
    private readonly FlatVectorsScorer vectorScorer;
    private readonly IndexInput vectorData;
    private readonly FieldInfos fieldInfos;
    private readonly Lucene.Store.IOContext dataContext;
    private readonly Lucene.Store.Directory directory;
    private readonly string vectorDataFN;
    // the reader this one was created from
    private readonly Lucene99FlatVectorsReader original;
    // opened lazily for merges and sequential reads, closed with this reader, guarded by this
    private IndexInput mergeVectorData;
    private IndexInput sequentialVectorData;
    // guarded by this
    private bool closed;
    // format version of the segment's files
    private readonly int version;

    /// <summary>
    /// Creates a Lucene99FlatVectorsReader.
    /// </summary>
    /// <param name = "state">the segment read state</param>
    /// <param name = "scorer">the flat vectors scorer</param>
    /// <param name = "accessHint">a data access hint, or null</param>
    public Lucene99FlatVectorsReader(SegmentReadState state, FlatVectorsScorer scorer)
    {
        this.fields = new IntObjectHashMap<FieldEntry>();
        int versionMeta = ReadMetadata(state);
        this.version = versionMeta;
        this.vectorScorer = scorer;
        this.fieldInfos = state.fieldInfos;
        this.directory = state.directory;
        this.original = this;
        // how these are read is up to whoever wraps this format
        dataContext = state.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS);
        this.vectorDataFN = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION);
        try
        {
            vectorData = OpenDataInput(state, versionMeta, vectorDataFN, Lucene99FlatVectorsFormat.VECTOR_DATA_CODEC_NAME, dataContext);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    /// <summary>
    /// Reads the same fields as {@code reader}, through {@code vectorData}.
    /// </summary>
    private Lucene99FlatVectorsReader(Lucene99FlatVectorsReader reader, IndexInput vectorData)
    {
        this.fields = reader.fields;
        this.version = reader.version;
        this.vectorScorer = reader.vectorScorer;
        this.fieldInfos = reader.fieldInfos;
        this.dataContext = reader.dataContext;
        this.directory = reader.directory;
        this.vectorDataFN = reader.vectorDataFN;
        this.original = reader.original;
        this.vectorData = vectorData;
    }

    /// <summary>
    /// Returns the format version the segment's files were written with.
    /// </summary>
    internal int GetVersion()
    {
        return version;
    }

    private int ReadMetadata(SegmentReadState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.META_EXTENSION);
        int versionMeta = -1;
        using (Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
        {
            Exception priorE = null;
            try
            {
                versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene99FlatVectorsFormat.META_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_START, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                ReadFields(meta, state.fieldInfos);
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(meta, priorE);
            }
        }

        return versionMeta;
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileName, string codecName, Lucene.Store.IOContext context)
    {
        IndexInput @in = state.directory.OpenInput(fileName, context);
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99FlatVectorsFormat.VERSION_START, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (versionMeta != versionVectorData)
            {
                throw new Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + versionMeta + ", " + codecName + "=" + versionVectorData, @in);
            }

            CodecUtil.RetrieveChecksum(@in);
            return @in;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @in);
            throw;
        }
    }

    private void ReadFields(Lucene.Store.ChecksumIndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = FieldEntry.Create(meta, info);
            fields.Put(info.number, fieldEntry);
        }
    }

    public override long RamBytesUsed()
    {
        return Lucene99FlatVectorsReader.SHALLOW_SIZE + fields.RamBytesUsed();
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        FieldEntry entry = GetFieldEntryOrThrow(fieldInfo.name);
        return Map.Of(Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION, entry.vectorDataLength);
    }

    public override int GetVectorCount(FieldInfo fieldInfo)
    {
        return GetFieldEntryOrThrow(fieldInfo.name).size;
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        CodecUtil.ChecksumEntireFile(vectorData, merge);
    }

    public override FlatVectorsReader GetMergeInstance()
    {
        IndexInput data = original.MergeVectorData();
        return data == vectorData ? this : new Lucene99FlatVectorsReader(this, data.Clone());
    }

    /// <summary>
    /// Returns the input for merges, opening the data file again if needed.
    /// </summary>
    private IndexInput MergeVectorData()
    {
        lock (this)
        {
            if (Asserts.Enabled && !(original == this))
                throw new InvalidOperationException("original==this");
            EnsureOpen();
            if (mergeVectorData == null)
            {
                mergeVectorData = VectorDataFor(Lucene.Store.IOContext.Merge().WithHints(SequentialHints()), sequentialVectorData);
            }

            return mergeVectorData;
        }
    }

    /// <summary>
    /// Returns the input for sequential reads by searches, opening the data file again if needed.
    /// </summary>
    private IndexInput SequentialVectorData()
    {
        lock (this)
        {
            if (Asserts.Enabled && !(original == this))
                throw new InvalidOperationException("original==this");
            EnsureOpen();

            if (sequentialVectorData == null)
            {
                // read by searches, even on a reader a merge opened
                sequentialVectorData = VectorDataFor(Lucene.Store.IOContext.DEFAULT.WithHints(SequentialHints()), mergeVectorData);
            }

            return sequentialVectorData;
        }
    }

    /// <summary>
    /// Returns an input efficient for {@code context}, opening the data file again if none is.
    /// </summary>
    private IndexInput VectorDataFor(Lucene.Store.IOContext context, IndexInput other)
    {
        if (vectorData.IsEfficientFor(context))
        {
            return vectorData;
        }

        if (other != null && other.IsEfficientFor(context))
        {
            return other;
        }

        try
        {
            return directory.OpenInput(vectorDataFN, context);
        }
        catch (FileNotFoundException _)
        {
            // an open reader outlives its files, so read through the input it already holds
            return vectorData;
        }
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this reader is closed");
        }
    }

    /// <summary>
    /// Returns the hints of the data file with sequential access.
    /// </summary>
    private object[] SequentialHints()
    {
        return [.. dataContext.RemoveHints(typeof(DataAccessHint)).ToArray(), DataAccessHint.SEQUENTIAL];
    }

    private FieldEntry GetFieldEntryOrThrow(string field)
    {
        FieldInfo info = fieldInfos.FieldInfo(field);
        FieldEntry entry;
        if (info == null || (entry = fields[info.number]) == null)
        {
            throw new ArgumentException("field=\"" + field + "\" not found");
        }

        return entry;
    }

    private FieldEntry GetFieldEntry(string field, VectorEncoding expectedEncoding)
    {
        FieldEntry fieldEntry = GetFieldEntryOrThrow(field);
        if (fieldEntry.vectorEncoding != expectedEncoding)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fieldEntry.vectorEncoding + " expected: " + expectedEncoding);
        }

        return fieldEntry;
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return LoadFloatVectorValues(field, vectorData);
    }

    public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        IndexInput data = access == DataAccessHint.SEQUENTIAL ? original.SequentialVectorData() : vectorData;
        return LoadFloatVectorValues(field, data);
    }

    private FloatVectorValues LoadFloatVectorValues(string field, IndexInput data)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT32);
        return OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, data);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.BYTE);
        return OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT16);
        return OffHeapFloat16VectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override FlatVectorsScorer GetFlatVectorScorer(string field)
    {
        return vectorScorer;
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT32);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.BYTE);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, short[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT16);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapFloat16VectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override void Dispose()
    {
        // the inputs can be the same
        HashSet<IndexInput> toClose = new LinkedHashSet<IndexInput>();
        lock (this)
        {
            if (closed)
            {
                return;
            }

            closed = true;
            toClose.Add(vectorData);
            toClose.Add(mergeVectorData);
            toClose.Add(sequentialVectorData);
            mergeVectorData = null;
            sequentialVectorData = null;
        }
        IOUtils.Dispose(toClose);
    }

    private record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, long vectorDataOffset, long vectorDataLength, int dimension, int size, OrdToDocDISIReaderConfiguration ordToDoc, FieldInfo info):ValidatedRecord
    {
        protected override void Validate()
        {
            if (similarityFunction != info.GetVectorSimilarityFunction())
            {
                throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.name + "\"; " + similarityFunction + " != " + info.GetVectorSimilarityFunction());
            }

            int infoVectorDimension = info.GetVectorDimension();
            if (infoVectorDimension != dimension)
            {
                throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + infoVectorDimension + " != " + dimension);
            }

            int byteSize = info.GetVectorEncoding() switch
            {
                VectorEncoding.BYTE => sizeof(byte),
                VectorEncoding.FLOAT16 => sizeof(short),
                VectorEncoding.FLOAT32 => sizeof(float)
            };
            long vectorBytes = checked((long)(infoVectorDimension) * byteSize);
            long numBytes = checked(vectorBytes * size);
            if (numBytes != vectorDataLength)
            {
                throw new InvalidOperationException("Vector data length " + vectorDataLength + " not matching size=" + size + " * dim=" + dimension + " * byteSize=" + byteSize + " = " + numBytes);
            }
        }

        internal static FieldEntry Create(IndexInput input, FieldInfo info)
        {
            VectorEncoding vectorEncoding = ReadVectorEncoding(input);
            VectorSimilarityFunction similarityFunction = ReadSimilarityFunction(input);
            var vectorDataOffset = input.ReadVLong();
            var vectorDataLength = input.ReadVLong();
            var dimension = input.ReadVInt();
            var size = input.ReadInt();
            var ordToDoc = OrdToDocDISIReaderConfiguration.FromStoredMeta(input, size);
            return new FieldEntry(similarityFunction, vectorEncoding, vectorDataOffset, vectorDataLength, dimension, size, ordToDoc, info);
        }
    }
}