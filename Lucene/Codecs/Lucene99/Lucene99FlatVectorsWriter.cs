using static Lucene.Codecs.Lucene99.Lucene99FlatVectorsFormat;
using static Lucene.Index.VectorEncoding;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Document.Column;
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

namespace Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsWriter : FlatVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly Lucene.Store.IndexOutput meta, vectorData;
    private readonly IOFunction<FieldInfo, FlatFieldVectorsWriter> fieldWriterFactory;
    private record FieldData(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
    }

    private readonly IList<FieldData> fields = new List<FieldData>();
    private bool finished;
    /// <summary>
    /// Constructs a writer that uses the default factory to build per-field vector storage. This
    /// default factory creates instances of {@link FlatFieldVectorsWriter} that store vector data as a
    /// List of on-heap arrays, one per-vector (see {@code DefaultFieldWriter}).
    /// </summary>
    /// <param name = "state">the segment write state</param>
    /// <param name = "scorer">the flat vectors scorer used to score vectors at index-build time</param>
    public Lucene99FlatVectorsWriter(SegmentWriteState state, FlatVectorsScorer scorer) : this(state, scorer, DefaultFieldWriter<object>.Create)
    {
    }

    /// <summary>
    /// Constructs a writer that uses the supplied {@code strategyFactory} to build per-field vector
    /// storage. The factory is consulted on every {@link #addField(FieldInfo)} call and returns a
    /// user-defined {@link FlatFieldVectorsWriter}.
    /// 
    /// <p>Note: the strategy is only consulted during indexing (i.e. via {@link #addField(FieldInfo)}
    /// and the subsequent {@link #flush}). Merges write directly to the new segment via {@link
    /// #mergeOneFlatVectorField} and do not go through the strategy.
    /// </summary>
    /// <param name = "state">the segment write state</param>
    /// <param name = "scorer">the flat vectors scorer used to score vectors at index-build time</param>
    /// <param name = "strategyFactory">the per-field storage factory; receives the {@link FieldInfo} for the
    ///     field being added and returns the {@link FlatFieldVectorsWriter} that will back it</param>
    public Lucene99FlatVectorsWriter(SegmentWriteState state, FlatVectorsScorer scorer, IOFunction<FieldInfo, FlatFieldVectorsWriter> strategyFactory) : base(scorer)
    {
        segmentWriteState = state;
        fieldWriterFactory = strategyFactory;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.META_EXTENSION);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION);
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            // how these are read is up to whoever wraps this format
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS));
            CodecUtil.WriteIndexHeader(meta, Lucene99FlatVectorsFormat.META_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene99FlatVectorsFormat.VECTOR_DATA_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override FlatFieldVectorsWriter AddField(FieldInfo fieldInfo)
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
        long total = SHALLOW_RAM_BYTES_USED;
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
    private static long AlignOutput(Lucene.Store.IndexOutput output)
    {
        return output.AlignFilePointer(4096);
    }

    private void WriteField(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int maxDoc)
    {
        // write vector values
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData);
        switch (encoding)
        {
            case BYTE:
                WriteByteVectors(fieldWriter);
                break;
            case FLOAT16:
                WriteFloat16Vectors(fieldWriter, fieldInfo);
                break;
            case FLOAT32:
                WriteFloat32Vectors(fieldWriter, fieldInfo);
                break;
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, fieldWriter.GetDocsWithFieldSet());
    }

    private void WriteFloat32Vectors(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(float)).Order(ByteOrder.LittleEndian);
        foreach (object v in fieldWriter.GetVectors())
        {
            buffer.AsSingleBuffer().Put((float[])(v));
            vectorData.WriteBytes(buffer.Array, buffer.Capacity);
        }
    }

    private void WriteFloat16Vectors(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(short)).Order(ByteOrder.LittleEndian);
        Int16Buffer shortBuffer = buffer.AsInt16Buffer();
        foreach (object v in fieldWriter.GetVectors())
        {
            shortBuffer.Rewind();
            shortBuffer.Put((short[])v);
            vectorData.WriteBytes(buffer.Array, buffer.Capacity);
        }
    }

    private void WriteByteVectors(FlatFieldVectorsWriter fieldWriter)
    {
        foreach (object v in fieldWriter.GetVectors())
        {
            byte[] vector = (byte[])(v);
            vectorData.WriteBytes(vector, vector.Length);
        }
    }

    private void WriteSortingField(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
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
            case BYTE:
                WriteSortedByteVectors(fieldWriter, ordMap);
                break;
            case FLOAT16:
                WriteSortedFloat16Vectors(fieldWriter, fieldInfo, ordMap);
                break;
            case FLOAT32:
                WriteSortedFloat32Vectors(fieldWriter, fieldInfo, ordMap);
				break;
		}

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, newDocsWithField);
    }

    private void WriteSortedFloat32Vectors(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int[] ordMap)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(float)).Order(ByteOrder.LittleEndian);
        foreach (int ordinal in ordMap)
        {
            float[] vector = (float[])((fieldWriter as FlatFieldVectorsWriter<float[]>).GetVectors()[ordinal]);
            buffer.AsSingleBuffer().Put(vector);
            vectorData.WriteBytes(buffer.Array, buffer.Capacity);
        }
    }

    private void WriteSortedFloat16Vectors(FlatFieldVectorsWriter fieldWriter, FieldInfo fieldInfo, int[] ordMap)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(short)).Order(ByteOrder.LittleEndian);
        Int16Buffer shortBuffer = buffer.AsInt16Buffer();
        foreach (int ordinal in ordMap)
        {
            short[] vector = (short[])((fieldWriter as FlatFieldVectorsWriter<short[]>).GetVectors()[ordinal]);
            shortBuffer.Rewind();
            shortBuffer.Put(vector);
            vectorData.WriteBytes(buffer.Array, buffer.Capacity);
        }
    }

    private void WriteSortedByteVectors(FlatFieldVectorsWriter fieldWriter, int[] ordMap)
    {
        foreach (int ordinal in ordMap)
        {
            byte[] vector = (byte[])(fieldWriter.GetVectors()[ordinal]);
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
                VectorEncoding.BYTE => WriteByteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState)),
                FLOAT16 => WriteFloat16VectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState)),
                VectorEncoding.FLOAT32 => WriteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState))
            };
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, docsWithField);
    }

    /// <summary>
    /// Merges a field by copying the stored bytes of each source segment's vectors, without decoding
    /// and re-encoding them. Every source must expose the field through one of the off-heap value
    /// classes that this format's reader creates, which read vector {@code ord} as the {@code
    /// vectorByteLength} little-endian bytes at {@code ord * vectorByteLength} of their slice: exactly
    /// what the per-vector path would write.
    ///
    /// <p>Sources are copied whole, in the same order as {@code KnnVectorsWriter.MergedVectorValues},
    /// so a source must not have deletions.
    /// </summary>
    /// <returns>the merged documents with a vector, or {@code null}, having written nothing, if the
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
                VectorEncoding.BYTE => reader.GetByteVectorValues(fieldInfo.name),
                VectorEncoding.FLOAT16 => reader.GetFloat16VectorValues(fieldInfo.name),
                VectorEncoding.FLOAT32 => reader.GetFloatVectorValues(fieldInfo.name)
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
            IndexInput slice = ((HasIndexSlice)values).GetSlice().Clone();
            slice.Seek(0);
            vectorData.CopyBytes(slice, slice.Length());
            KnnVectorValues.DocIndexIterator iterator = values.GetEnumerator();
            for (int doc = iterator.NextDoc(); doc != NO_MORE_DOCS; doc = iterator.NextDoc())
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
    /// Returns whether the stored bytes of {@code values} can be copied as they are. {@code reader}
    /// must read this format, directly or through {@link Lucene99HnswVectorsReader}, from files
    /// written with the current version. {@code values} must be one of the value classes declared in
    /// {@link OffHeapFloatVectorValues}, {@link OffHeapFloat16VectorValues} and {@link
    /// OffHeapByteVectorValues}, which read vector {@code ord} as the bytes at {@code ord *
    /// vectorByteLength} of their slice; the slice length proves that vectors are stored back to back
    /// without padding.
    /// </summary>
    private static bool CanCopyRaw(KnnVectorsReader reader, KnnVectorValues values, int dimension, long vectorByteLength)
    {
        if (reader is Lucene99HnswVectorsReader hnswReader)
        {
            reader = hnswReader.GetFlatVectorsReader();
        }

        if ((reader is Lucene99FlatVectorsReader flatReader && flatReader.GetVersion() == Lucene99FlatVectorsFormat.VERSION_CURRENT) == false)
        {
            return false;
        }

        Type declaringClass = values.GetType().DeclaringType;
        return (declaringClass == typeof(OffHeapFloatVectorValues) || declaringClass == typeof(OffHeapFloat16VectorValues) || declaringClass == typeof(OffHeapByteVectorValues)) && values.Dimension() == dimension && ((HasIndexSlice)values).GetSlice().Length() == values.Size() * vectorByteLength;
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
        OrdToDocDISIReaderConfiguration.WriteStoredMeta(DIRECT_MONOTONIC_BLOCK_SHIFT, meta, vectorData, count, maxDoc, docsWithField);
    }

    /// <summary>
    /// Writes the byte vector values to the output and returns a set of documents that contains
    /// vectors.
    /// </summary>
    private static DocsWithFieldSet WriteByteVectorData(Lucene.Store.IndexOutput output, ByteVectorValues byteVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        KnnVectorValues.DocIndexIterator iter = byteVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            byte[] binaryValue = byteVectorValues.VectorValue(iter.Index());
            if (Asserts.Enabled && !(binaryValue.Length == byteVectorValues.Dimension() * VectorEncoding.BYTE.ByteSize()))
                throw new InvalidOperationException("binaryValue.length==byteVectorValues.Dimension()*VectorEncoding.BYTE.byteSize");
            output.WriteBytes(binaryValue, binaryValue.Length);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    private static DocsWithFieldSet WriteVectorData(Lucene.Store.IndexOutput output, FloatVectorValues floatVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        using Special.ByteBuffer buffer = Special.ByteBuffer.Allocate(floatVectorValues.Dimension() * VectorEncoding.FLOAT32.ByteSize()).Order(ByteOrder.LittleEndian);
        KnnVectorValues.DocIndexIterator iter = floatVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            float[] value = floatVectorValues.VectorValue(iter.Index());
            buffer.AsFloatBuffer().Put(value);
            output.WriteBytes(buffer.Array, buffer.Limit);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    private static DocsWithFieldSet WriteFloat16VectorData(Lucene.Store.IndexOutput output, Float16VectorValues float16VectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        ByteBuffer buffer = ByteBuffer.Allocate(float16VectorValues.Dimension() * VectorEncoding.FLOAT16.ByteSize()).Order(ByteOrder.LittleEndian);
        Int16Buffer shortBuffer = buffer.AsInt16Buffer();
        KnnVectorValues.DocIndexIterator iter = float16VectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            short[] value = float16VectorValues.VectorValue(iter.Index());
            shortBuffer.Rewind();
            shortBuffer.Put(value);
            output.WriteBytes(buffer.Array, buffer.Limit);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, vectorData);
    }

    /// <summary>
    /// Default {@link FlatFieldVectorsWriter} implementation: stores vectors on-heap in an {@link
    /// ArrayList}, copying each value via {@link #copyValue} on {@link #addValue}. This is the
    /// implementation used when {@link Lucene99FlatVectorsWriter} is constructed without a strategy
    /// factory.
    /// </summary>
    private abstract class DefaultFieldWriter<T> : FlatFieldVectorsWriter<T>
        where T: class
    {
        private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DefaultFieldWriter<T>));
        private readonly FieldInfo fieldInfo;
        private readonly DocsWithFieldSet docsWithField;
        private readonly List<T> vectors;
        private bool finished;
        private int lastDocID = -1;
        public static FlatFieldVectorsWriter Create(FieldInfo fieldInfo)
        {
            int dim = fieldInfo.GetVectorDimension();
            return fieldInfo.GetVectorEncoding() switch
            {
                BYTE => new AnonymousDefaultFieldWriter(fieldInfo, dim),
                FLOAT16 => new AnonymousDefaultFieldWriter1(fieldInfo, dim),
                FLOAT32 => new AnonymousDefaultFieldWriter2(fieldInfo, dim)};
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

            private readonly Lucene.Index.FieldInfo fieldInfo;
            private readonly int dim;
            public AnonymousDefaultFieldWriter(Lucene.Index.FieldInfo fieldInfo, int dim) : base(fieldInfo)
            {
                this.fieldInfo = fieldInfo;
                this.dim = dim;
            }
        }

        private sealed class AnonymousDefaultFieldWriter1(Lucene.Index.FieldInfo fieldInfo, int dim) : DefaultFieldWriter<short[]>(fieldInfo)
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

            private readonly Lucene.Index.FieldInfo fieldInfo;
            private readonly int dim;
            public AnonymousDefaultFieldWriter2(Lucene.Index.FieldInfo fieldInfo, int dim) : base(fieldInfo)
            {
                this.fieldInfo = fieldInfo;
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
        /// and vectors are recorded only after every {@code fill} has returned, so the writer is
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
            long size = SHALLOW_RAM_BYTES_USED;
            if (vectors.Count == 0)
                return size;
            return size + docsWithField.RamBytesUsed() + (long)(vectors.Count) * (RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) + (long)(vectors.Count) * fieldInfo.GetVectorDimension() * fieldInfo.GetVectorEncoding().ByteSize();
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

    private interface FieldWriter: FlatFieldVectorsWriter
    {

    }
}