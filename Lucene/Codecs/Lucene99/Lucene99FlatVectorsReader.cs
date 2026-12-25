using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;

namespace Lucene.Codecs.Lucene99;

/// <summary>
/// Reads vectors from the index segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene99FlatVectorsReader : FlatVectorsReader
{
    private static readonly long ShallowSize = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsFormat));
    private readonly IntObjectHashMap<FieldEntry> fields;
    private readonly IFlatVectorsScorer vectorScorer;
    private readonly IndexInput vectorData;
    private readonly FieldInfos fieldInfos;
    private readonly IOContext dataContext;
    private readonly Directory directory;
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
    public Lucene99FlatVectorsReader(SegmentReadState state, IFlatVectorsScorer scorer)
    {
        this.fields = new IntObjectHashMap<FieldEntry>();
        int versionMeta = ReadMetadata(state);
        this.version = versionMeta;
        this.vectorScorer = scorer;
        this.fieldInfos = state.fieldInfos;
        this.directory = state.directory;
        this.original = this;
        // how these are read is up to whoever wraps this format
        dataContext = state.context.Union(FileTypeHint.Data, FileDataHint.KnnVectors);
        this.vectorDataFN = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VectorDataExtension);
        try
        {
            vectorData = OpenDataInput(state, versionMeta, vectorDataFN, Lucene99FlatVectorsFormat.VectorDataCodecName, dataContext);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    /// <summary>
    /// Reads the same fields as <c>reader</c>, through <c>vectorData</c>.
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
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.MetaExtension);
        int versionMeta = -1;
        using (ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
        {
            Exception priorE = null;
            try
            {
                versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene99FlatVectorsFormat.MetaCodecName, Lucene99FlatVectorsFormat.VersionStart, Lucene99FlatVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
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

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileName, string codecName, IOContext context)
    {
        IndexInput @in = state.directory.OpenInput(fileName, context);
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99FlatVectorsFormat.VersionStart, Lucene99FlatVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            if (versionMeta != versionVectorData)
            {
                throw new CorruptIndexException("Format versions mismatch: meta=" + versionMeta + ", " + codecName + "=" + versionVectorData, @in);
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

    private void ReadFields(ChecksumIndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = FieldEntry.Create(meta, info);
            fields.Put(info.number, fieldEntry);
        }
    }

    public override long RamBytesUsed()
    {
        return Lucene99FlatVectorsReader.ShallowSize + fields.RamBytesUsed();
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        FieldEntry entry = GetFieldEntryOrThrow(fieldInfo.name);
        return Map.Of(Lucene99FlatVectorsFormat.VectorDataExtension, entry.vectorDataLength);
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
                mergeVectorData = VectorDataFor(IOContext.Merge().WithHints(SequentialHints()), sequentialVectorData);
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
                sequentialVectorData = VectorDataFor(IOContext.Default.WithHints(SequentialHints()), mergeVectorData);
            }

            return sequentialVectorData;
        }
    }

    /// <summary>
    /// Returns an input efficient for <c>context</c>, opening the data file again if none is.
    /// </summary>
    private IndexInput VectorDataFor(IOContext context, IndexInput other)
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
        catch (FileNotFoundException)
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
        return [.. dataContext.RemoveHints(typeof(DataAccessHint)).ToArray(), DataAccessHint.Sequential];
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
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fieldEntry.vectorEncoding.Name() + " expected: " + expectedEncoding.Name());
        }

        return fieldEntry;
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return LoadFloatVectorValues(field, vectorData);
    }

    public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        IndexInput data = access == DataAccessHint.Sequential ? original.SequentialVectorData() : vectorData;
        return LoadFloatVectorValues(field, data);
    }

    private FloatVectorValues LoadFloatVectorValues(string field, IndexInput data)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Float32);
        return OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, data);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Byte);
        return OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Float16);
        return OffHeapFloat16VectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override IFlatVectorsScorer GetFlatVectorScorer(string field)
    {
        return vectorScorer;
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Float32);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Byte);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, short[] target)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.Float16);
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

    private record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, long vectorDataOffset, long vectorDataLength, int dimension, int size, OrdToDocDISIReaderConfiguration ordToDoc, FieldInfo info) : ValidatedRecord
    {
        protected override void Validate()
        {
            if (similarityFunction != info.GetVectorSimilarityFunction())
            {
                throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.name + "\"; " + similarityFunction.Name() + " != " + info.GetVectorSimilarityFunction().Name());
            }

            int infoVectorDimension = info.GetVectorDimension();
            if (infoVectorDimension != dimension)
            {
                throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + infoVectorDimension + " != " + dimension);
            }

            int byteSize = info.GetVectorEncoding() switch
            {
                VectorEncoding.Byte => sizeof(byte),
                VectorEncoding.Float16 => sizeof(short),
                VectorEncoding.Float32 => sizeof(float)
            };
            long vectorBytes = checked((long)infoVectorDimension * byteSize);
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
