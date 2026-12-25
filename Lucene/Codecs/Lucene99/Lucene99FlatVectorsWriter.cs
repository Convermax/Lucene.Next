using System.Runtime.InteropServices;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Documents.Columns;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.Lucene99.Lucene99FlatVectorsFormat;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs.Lucene99;

/// <summary>
/// Writes vector values to index segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene99FlatVectorsWriter : FlatVectorsWriter
{
    private static readonly long ShallowRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly IndexOutput meta, vectorData;
    private readonly IOFunction<FieldInfo, IFlatFieldVectorsWriter> fieldWriterFactory;
    private record FieldData(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
    }

    private readonly IList<FieldData> fields = new List<FieldData>();
    private bool finished;
    /// <summary>
    /// Constructs a writer that uses the default factory to build per-field vector storage. This
    /// default factory creates instances of <c>FlatFieldVectorsWriter</c> that store vector data as a
    /// List of on-heap arrays, one per-vector (see <c>DefaultFieldWriter</c>).
    /// </summary>
    /// <param name="state">the segment write state</param>
    /// <param name="scorer">the flat vectors scorer used to score vectors at index-build time</param>
    public Lucene99FlatVectorsWriter(SegmentWriteState state, IFlatVectorsScorer scorer) : this(state, scorer, DefaultFieldWriter<object>.Create)
    {
    }

    /// <summary>
    /// <para>
    /// Constructs a writer that uses the supplied <c>strategyFactory</c> to build per-field vector
    /// storage. The factory is consulted on every <see cref="AddField(FieldInfo)"/> call and returns a
    /// user-defined <c>FlatFieldVectorsWriter</c>.
    /// </para>
    /// <para>
    /// Note: the strategy is only consulted during indexing (i.e. via <see cref="AddField(FieldInfo)"/>
    /// and the subsequent <see cref="Flush"/>). Merges write directly to the new segment via <see cref="MergeOneFlatVectorField"/> and do not go through the strategy.
    /// </para>
    /// </summary>
    /// <param name="state">the segment write state</param>
    /// <param name="scorer">the flat vectors scorer used to score vectors at index-build time</param>
    /// <param name="strategyFactory">the per-field storage factory; receives the <see cref="FieldInfo"/> for the
    ///     field being added and returns the <c>FlatFieldVectorsWriter</c> that will back it</param>
    public Lucene99FlatVectorsWriter(SegmentWriteState state, IFlatVectorsScorer scorer, IOFunction<FieldInfo, IFlatFieldVectorsWriter> strategyFactory) : base(scorer)
    {
        segmentWriteState = state;
        fieldWriterFactory = strategyFactory;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.MetaExtension);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VectorDataExtension);
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            // how these are read is up to whoever wraps this format
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context.Union(FileTypeHint.Data, FileDataHint.KnnVectors));
            CodecUtil.WriteIndexHeader(meta, Lucene99FlatVectorsFormat.MetaCodecName, Lucene99FlatVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene99FlatVectorsFormat.VectorDataCodecName, Lucene99FlatVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override IFlatFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        var newFieldWriter = fieldWriterFactory(fieldInfo);
        fields.Add(new FieldData(newFieldWriter, fieldInfo));
        return newFieldWriter;
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (var field in fields)
        {
            if (sortMap == null)
            {
                WriteField(field.fieldWriter, field.fieldInfo, maxDoc);
            }
            else
            {
                WriteSortingField(field.fieldWriter, field.fieldInfo, maxDoc, sortMap);
            }

            field.fieldWriter.Finish();
        }
    }

    public override void Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("already finished");
        }

        finished = true;
        if (meta != null)
        {
            // write end of fields marker
            meta.WriteInt(-1);
            CodecUtil.WriteFooter(meta);
        }

        if (vectorData != null)
        {
            CodecUtil.WriteFooter(vectorData);
        }
    }

    public override long RamBytesUsed()
    {
        long total = ShallowRamBytesUsed;
        foreach (var field in fields)
        {
            total += field.fieldWriter.RamBytesUsed();
        }

        return total;
    }

    /// <summary>
    /// Page-aligns vector data for every encoding, so a vector whose size divides 4 KB or is a
    /// multiple of it (e.g. 1024-dim float32, 1024- or 4096-dim float16, 1024-dim byte) never
    /// straddles a page boundary and a rescoring read touches no extra page. Also a multiple of the
    /// 64-byte alignment that is optimal for Arm Neoverse machines.
    /// </summary>
    private static long AlignOutput(IndexOutput output)
    {
        return output.AlignFilePointer(4096);
    }

    private void WriteField(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int maxDoc)
    {
        // write vector values
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData);
        switch (encoding)
        {
            case VectorEncoding.Byte:
                WriteByteVectors(fieldWriter);
                break;
            case VectorEncoding.Float16:
                WriteFloat16Vectors(fieldWriter, fieldInfo);
                break;
            case VectorEncoding.Float32:
                WriteFloat32Vectors(fieldWriter, fieldInfo);
                break;
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, fieldWriter.GetDocsWithFieldSet());
    }

    private void WriteFloat32Vectors(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
        byte[] buffer = new byte[fieldInfo.GetVectorDimension() * sizeof(float)];
        foreach (object v in fieldWriter.GetVectors())
        {
            MemoryMarshal.AsBytes<float>((float[])v).CopyTo(buffer);
            vectorData.WriteBytes(buffer, buffer.Length);
        }
    }

    private void WriteFloat16Vectors(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
        byte[] buffer = new byte[fieldInfo.GetVectorDimension() * sizeof(short)];
        foreach (object v in fieldWriter.GetVectors())
        {
            MemoryMarshal.AsBytes<short>((short[])v).CopyTo(buffer);
            vectorData.WriteBytes(buffer, buffer.Length);
        }
    }

    private void WriteByteVectors(IFlatFieldVectorsWriter fieldWriter)
    {
        foreach (object v in fieldWriter.GetVectors())
        {
            byte[] vector = (byte[])v;
            vectorData.WriteBytes(vector, vector.Length);
        }
    }

    private void WriteSortingField(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        var docsWithFieldSet = fieldWriter.GetDocsWithFieldSet();
        // new ord to old ord
        int[] ordMap = new int[docsWithFieldSet.Cardinality()];
        DocsWithFieldSet newDocsWithField = new DocsWithFieldSet();
        MapOldOrdToNewOrd(docsWithFieldSet, sortMap, null, ordMap, newDocsWithField);
        // write vector values
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData);
        switch (encoding)
        {
            case VectorEncoding.Byte:
                WriteSortedByteVectors(fieldWriter, ordMap);
                break;
            case VectorEncoding.Float16:
                WriteSortedFloat16Vectors(fieldWriter, fieldInfo, ordMap);
                break;
            case VectorEncoding.Float32:
                WriteSortedFloat32Vectors(fieldWriter, fieldInfo, ordMap);
                break;
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, newDocsWithField);
    }

    private void WriteSortedFloat32Vectors(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int[] ordMap)
    {
        byte[] buffer = new byte[fieldInfo.GetVectorDimension() * sizeof(float)];
        foreach (int ordinal in ordMap)
        {
            float[] vector = (float[])(fieldWriter as FlatFieldVectorsWriter<float[]>).GetVectors()[ordinal];
            MemoryMarshal.AsBytes<float>(vector).CopyTo(buffer);
            vectorData.WriteBytes(buffer, buffer.Length);
        }
    }

    private void WriteSortedFloat16Vectors(IFlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int[] ordMap)
    {
        byte[] buffer = new byte[fieldInfo.GetVectorDimension() * sizeof(short)];
        foreach (int ordinal in ordMap)
        {
            short[] vector = (short[])(fieldWriter as FlatFieldVectorsWriter<short[]>).GetVectors()[ordinal];
            MemoryMarshal.AsBytes<short>(vector).CopyTo(buffer);
            vectorData.WriteBytes(buffer, buffer.Length);
        }
    }

    private void WriteSortedByteVectors(IFlatFieldVectorsWriter fieldWriter, int[] ordMap)
    {
        foreach (int ordinal in ordMap)
        {
            byte[] vector = (byte[])fieldWriter.GetVectors()[ordinal];
            vectorData.WriteBytes(vector, vector.Length);
        }
    }

    public override void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState)
    {
        // Since we know we will not be searching for additional indexing, we can just write the
        // vectors directly to the new segment.
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData);
        // No need to use temporary file as we don't have to re-open for reading
        DocsWithFieldSet docsWithField = CopyRawVectorData(fieldInfo, mergeState);
        if (docsWithField == null)
        {
            docsWithField = encoding switch
            {
                VectorEncoding.Byte => WriteByteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState)),
                VectorEncoding.Float16 => WriteFloat16VectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState)),
                VectorEncoding.Float32 => WriteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState))
            };
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, docsWithField);
    }

    /// <summary>
    /// <para>
    /// Merges a field by copying the stored bytes of each source segment's vectors, without decoding
    /// and re-encoding them. Every source must expose the field through one of the off-heap value
    /// classes that this format's reader creates, which read vector <c>ord</c> as the <c>vectorByteLength</c> little-endian bytes at <c>ord * vectorByteLength</c> of their slice: exactly
    /// what the per-vector path would write.
    /// </para>
    /// <para>
    /// Sources are copied whole, in the same order as <c>KnnVectorsWriter.MergedVectorValues</c>,
    /// so a source must not have deletions.
    /// </para>
    /// </summary>
    /// <returns>the merged documents with a vector, or <c>null</c>, having written nothing, if the
    /// merge sorts documents or any source does not qualify</returns>
    private DocsWithFieldSet CopyRawVectorData(FieldInfo fieldInfo, MergeState mergeState)
    {
        if (mergeState.needsIndexSort)
        {
            // documents of different segments interleave
            return null;
        }

        int dimension = fieldInfo.GetVectorDimension();
        long vectorByteLength = (long)dimension * fieldInfo.GetVectorEncoding().ByteSize();
        IList<KnnVectorValues> sources = new List<KnnVectorValues>();
        IList<MergeState.DocMap> docMaps = new List<MergeState.DocMap>();
        for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
        {
            if (MergedVectorValues.HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name) == false)
            {
                continue;
            }

            if (mergeState.liveDocs[i] != null)
            {
                // deleted vectors split the copy into short runs, which are not worth it
                return null;
            }

            KnnVectorsReader reader = mergeState.knnVectorsReaders[i];
            if (reader == null)
            {
                continue;
            }

            KnnVectorValues values = fieldInfo.GetVectorEncoding() switch
            {
                VectorEncoding.Byte => reader.GetByteVectorValues(fieldInfo.name),
                VectorEncoding.Float16 => reader.GetFloat16VectorValues(fieldInfo.name),
                VectorEncoding.Float32 => reader.GetFloatVectorValues(fieldInfo.name)
            };
            if (values == null || values.Size() == 0)
            {
                continue; // contributes no vectors; empty off-heap values have no slice
            }

            KnnVectorsReader fieldReader = reader.UnwrapReaderForField(fieldInfo.name);
            if (CanCopyRaw(fieldReader, values, dimension, vectorByteLength) == false)
            {
                return null;
            }

            sources.Add(values);
            docMaps.Add(mergeState.docMaps[i]);
        }

        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        for (int i = 0; i < sources.Count; i++)
        {
            KnnVectorValues values = sources[i];
            MergeState.DocMap docMap = docMaps[i];
            IndexInput slice = ((IHasIndexSlice)values).GetSlice().Clone();
            slice.Seek(0);
            vectorData.CopyBytes(slice, slice.Length());
            KnnVectorValues.DocIndexIterator iterator = values.GetEnumerator();
            for (int doc = iterator.NextDoc(); doc != NoMoreDocs; doc = iterator.NextDoc())
            {
                int mappedDoc = docMap(doc);
                if (Asserts.Enabled && !(mappedDoc != -1))
                    throw new InvalidOperationException("source without deletions maps doc " + doc + " to -1");
                docsWithField.Add(mappedDoc);
            }
        }

        return docsWithField;
    }

    /// <summary>
    /// Returns whether the stored bytes of <c>values</c> can be copied as they are. <c>reader</c>
    /// must read this format, directly or through <see cref="Lucene99HnswVectorsReader"/>, from files
    /// written with the current version. <c>values</c> must be one of the value classes declared in
    /// <see cref="OffHeapFloatVectorValues"/>, <see cref="OffHeapFloat16VectorValues"/> and <see cref="OffHeapByteVectorValues"/>, which read vector <c>ord</c> as the bytes at <c>ord * vectorByteLength</c> of their slice; the slice length proves that vectors are stored back to back
    /// without padding.
    /// </summary>
    private static bool CanCopyRaw(KnnVectorsReader reader, KnnVectorValues values, int dimension, long vectorByteLength)
    {
        if (reader is Lucene99HnswVectorsReader hnswReader)
        {
            reader = hnswReader.GetFlatVectorsReader();
        }

        if ((reader is Lucene99FlatVectorsReader flatReader && flatReader.GetVersion() == Lucene99FlatVectorsFormat.VersionCurrent) == false)
        {
            return false;
        }

        Type declaringClass = values.GetType().DeclaringType;
        return (declaringClass == typeof(OffHeapFloatVectorValues) || declaringClass == typeof(OffHeapFloat16VectorValues) || declaringClass == typeof(OffHeapByteVectorValues)) && values.Dimension() == dimension && ((IHasIndexSlice)values).GetSlice().Length() == values.Size() * vectorByteLength;
    }

    private void WriteMeta(FieldInfo field, int maxDoc, long vectorDataOffset, long vectorDataLength, DocsWithFieldSet docsWithField)
    {
        meta.WriteInt(field.number);
        meta.WriteInt(field.GetVectorEncoding().Ordinal());
        meta.WriteInt(field.GetVectorSimilarityFunction().Ordinal());
        meta.WriteVLong(vectorDataOffset);
        meta.WriteVLong(vectorDataLength);
        meta.WriteVInt(field.GetVectorDimension());
        // write docIDs
        int count = docsWithField.Cardinality();
        meta.WriteInt(count);
        OrdToDocDISIReaderConfiguration.WriteStoredMeta(DirectMonotonicBlockShift, meta, vectorData, count, maxDoc, docsWithField);
    }

    /// <summary>
    /// Writes the byte vector values to the output and returns a set of documents that contains
    /// vectors.
    /// </summary>
    private static DocsWithFieldSet WriteByteVectorData(IndexOutput output, ByteVectorValues byteVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        KnnVectorValues.DocIndexIterator iter = byteVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NoMoreDocs; docV = iter.NextDoc())
        {
            // write vector
            byte[] binaryValue = byteVectorValues.VectorValue(iter.Index());
            if (Asserts.Enabled && !(binaryValue.Length == byteVectorValues.Dimension() * VectorEncoding.Byte.ByteSize()))
                throw new InvalidOperationException("binaryValue.length==byteVectorValues.Dimension()*VectorEncoding.BYTE.byteSize");
            output.WriteBytes(binaryValue, binaryValue.Length);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    private static DocsWithFieldSet WriteVectorData(IndexOutput output, FloatVectorValues floatVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        byte[] buffer = new byte[floatVectorValues.Dimension() * VectorEncoding.Float32.ByteSize()];
        KnnVectorValues.DocIndexIterator iter = floatVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NoMoreDocs; docV = iter.NextDoc())
        {
            // write vector
            float[] value = floatVectorValues.VectorValue(iter.Index());
            MemoryMarshal.AsBytes<float>(value).CopyTo(buffer);
            output.WriteBytes(buffer, buffer.Length);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    private static DocsWithFieldSet WriteFloat16VectorData(IndexOutput output, Float16VectorValues float16VectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        byte[] buffer = new byte[float16VectorValues.Dimension() * VectorEncoding.Float16.ByteSize()];
        KnnVectorValues.DocIndexIterator iter = float16VectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NoMoreDocs; docV = iter.NextDoc())
        {
            // write vector
            short[] value = float16VectorValues.VectorValue(iter.Index());
            MemoryMarshal.AsBytes<short>(value).CopyTo(buffer);
            output.WriteBytes(buffer, buffer.Length);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, vectorData);
    }

    /// <summary>
    /// Default <c>FlatFieldVectorsWriter</c> implementation: stores vectors on-heap in an <see cref="List{T}"/>, copying each value via <c>CopyValue</c> on <c>AddValue</c>. This is the
    /// implementation used when <see cref="Lucene.Codecs.Lucene99.Lucene99FlatVectorsWriter"/> is constructed without a strategy
    /// factory.
    /// </summary>
    private abstract class DefaultFieldWriter<T> : FlatFieldVectorsWriter<T>
        where T : class
    {
        private static readonly long ShallowRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(DefaultFieldWriter<T>));
        private readonly FieldInfo fieldInfo;
        private readonly DocsWithFieldSet docsWithField;
        private readonly List<T> vectors;
        private bool finished;
        private int lastDocID = -1;
        internal static IFlatFieldVectorsWriter Create(FieldInfo fieldInfo)
        {
            int dim = fieldInfo.GetVectorDimension();
            return fieldInfo.GetVectorEncoding() switch
            {
                VectorEncoding.Byte => new AnonymousDefaultFieldWriter(fieldInfo, dim),
                VectorEncoding.Float16 => new AnonymousDefaultFieldWriter1(fieldInfo, dim),
                VectorEncoding.Float32 => new AnonymousDefaultFieldWriter2(fieldInfo, dim)
            };
        }

        private sealed class AnonymousDefaultFieldWriter : DefaultFieldWriter<byte[]>
        {
            public override byte[] CopyValue(byte[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }

            internal override byte[] NewVector()
            {
                return new byte[dim];
            }

            private readonly int dim;
            public AnonymousDefaultFieldWriter(FieldInfo fieldInfo, int dim) : base(fieldInfo)
            {
                this.dim = dim;
            }
        }

        private sealed class AnonymousDefaultFieldWriter1(FieldInfo fieldInfo, int dim) : DefaultFieldWriter<short[]>(fieldInfo)
        {
            public override short[] CopyValue(short[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }

            internal override short[] NewVector()
            {
                return new short[dim];
            }
        }

        private sealed class AnonymousDefaultFieldWriter2 : DefaultFieldWriter<float[]>
        {
            public override float[] CopyValue(float[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }

            internal override float[] NewVector()
            {
                return new float[dim];
            }

            private readonly int dim;
            public AnonymousDefaultFieldWriter2(FieldInfo fieldInfo, int dim) : base(fieldInfo)
            {
                this.dim = dim;
            }
        }

        internal DefaultFieldWriter(FieldInfo fieldInfo) : base()
        {
            this.fieldInfo = fieldInfo;
            this.docsWithField = new DocsWithFieldSet();
            vectors = new List<T>();
        }

        public override void AddValue(int docID, T vectorValue)
        {
            if (finished)
            {
                throw new InvalidOperationException("already finished, cannot add more values");
            }

            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            T copy = CopyValue(vectorValue);
            docsWithField.Add(docID);
            vectors.Add(copy);
            lastDocID = docID;
        }

        /// <summary>
        /// Returns a new, empty array for one vector of this field's dimension.
        /// </summary>
        internal abstract T NewVector();

        /// <summary>
        /// Fills each vector straight into a newly allocated array, so a vector is copied once. Doc IDs
        /// and vectors are recorded only after every <c>fill</c> has returned, so the writer is
        /// unchanged if the cursor throws.
        /// </summary>
        public override void AddDenseValues(int firstDocID, VectorValuesCursor<T> values)
        {
            if (finished)
            {
                throw new InvalidOperationException("already finished, cannot add more values");
            }

            if (Asserts.Enabled && !(firstDocID > lastDocID))
                throw new InvalidOperationException("firstDocID>lastDocID");
            int count = values.Size();
            if (count == 0)
            {
                return;
            }

            IList<T> batch = new List<T>(count);
            for (int i = 0; i < count; i++)
            {
                T vector = NewVector();
                values.Fill(vector, 0, 1);
                batch.Add(vector);
            }

            vectors.AddAll(batch);
            docsWithField.AddRange(firstDocID, firstDocID + count);
            lastDocID = firstDocID + count - 1;
        }

        public override long RamBytesUsed()
        {
            long size = ShallowRamBytesUsed;
            if (vectors.Count == 0)
                return size;
            return size + docsWithField.RamBytesUsed() + (long)vectors.Count * (RamUsageEstimator.NumBytesObjectRef + RamUsageEstimator.NumBytesArrayHeader) + (long)vectors.Count * fieldInfo.GetVectorDimension() * fieldInfo.GetVectorEncoding().ByteSize();
        }

        public override IList<T> GetVectors()
        {
            return vectors;
        }

        public override DocsWithFieldSet GetDocsWithFieldSet()
        {
            return docsWithField;
        }

        public override void Finish()
        {
            if (finished)
            {
                return;
            }

            this.finished = true;
        }

        public override bool IsFinished()
        {
            return finished;
        }
    }

    private interface IFieldWriter : IFlatFieldVectorsWriter
    {
    }
}
