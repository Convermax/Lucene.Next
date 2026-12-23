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
    // the reader that owns the mapping merges read
    private readonly Lucene99FlatVectorsReader original;
    private IndexInput mergeVectorData;
    // merge instances handed out and not yet finished
    private int mergeInstances;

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
    /// Reads the same fields as {@code reader}, through the mapping a merge opened for itself.
    /// </summary>
    private Lucene99FlatVectorsReader(Lucene99FlatVectorsReader reader, IndexInput vectorData)
    {
        this.fields = reader.fields;
        this.vectorScorer = reader.vectorScorer;
        this.fieldInfos = reader.fieldInfos;
        this.dataContext = reader.dataContext;
        this.directory = reader.directory;
        this.vectorDataFN = reader.vectorDataFN;
        this.original = reader.original;
        this.vectorData = vectorData;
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
        bool success = false;
        try
        {
            FlatVectorsReader mergeInstance = new Lucene99FlatVectorsReader(this, data.Clone());
            success = true;
            return mergeInstance;
        }
        finally
        {
            if (success == false)
            {
                original.ReleaseMergeVectorData();
            }
        }
    }

    /// <summary>
    /// The vectors as a merge reads them, front to back and once. Advice belongs to a mapping, so a
    /// merge maps the file again. Mapped on the first merge, released by {@link #finishMerge()}.
    /// </summary>
    private IndexInput MergeVectorData()
    {
        lock (this)
        {
            if (!(original == this))
                throw new InvalidOperationException("original==this");
            if (mergeVectorData == null)
            {
                if (dataContext.DoContext() == Lucene.Store.IOContext.Context.MERGE)
                {
                    // opened by a merge to begin with, so it already reads the file front to back
                    mergeVectorData = vectorData;
                }
                else
                {
                    try
                    {
                        mergeVectorData = directory.OpenInput(vectorDataFN, Lucene.Store.IOContext.Merge().WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.SEQUENTIAL, NoReuseHint.INSTANCE));
                    }
                    catch (FileNotFoundException _)
                    {
                        // an open reader outlives its files, so fall back to the mapping it already holds
                        mergeVectorData = vectorData;
                    }
                }
            }

            mergeInstances++;
            return mergeVectorData;
        }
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
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT32);
        return OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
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

    /// <summary>
    /// Closes the mapping a merge used, once no merge instance holds it. A later merge maps the file
    /// again.
    /// </summary>
    public override void FinishMerge()
    {
        original.ReleaseMergeVectorData();
    }

    private void ReleaseMergeVectorData()
    {
        lock (this)
        {
            if (!(original == this))
                throw new InvalidOperationException("original==this");
            if (--mergeInstances > 0)
            {
                return;
            }

            if (mergeVectorData != null && mergeVectorData != vectorData)
            {
                mergeVectorData.Dispose();
            }

            mergeVectorData = null;
        }
    }

    public override void Dispose()
    {
        IOUtils.Dispose(vectorData, MergeVectorDataToClose());
    }

    /// <summary>
    /// The mapping a merge opened, read under the lock that guards it, closed outside it.
    /// </summary>
    private IndexInput MergeVectorDataToClose()
    {
        lock (this)
        {
            return original == this && mergeVectorData != vectorData ? mergeVectorData : null;
        }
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