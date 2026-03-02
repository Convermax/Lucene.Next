using static Lucene.Codecs.Lucene99.Lucene99FlatVectorsFormat;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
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
using System.Collections;

namespace Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsWriter : FlatVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly Lucene.Store.IndexOutput meta, vectorData;
    private readonly IOFunction<FieldInfo, FlatFieldVectorsWriter<object>> fieldWriterFactory;
    private record FieldData(FlatFieldVectorsWriter<object> fieldWriter, FieldInfo fieldInfo)
    {
    }

    private readonly IList<FieldData> fields = new List();
    private bool finished;
    /// <summary>
    /// Constructs a writer that uses the default factory to build per-field vector storage. This
    /// default factory creates instances of {@link FlatFieldVectorsWriter} that store vector data as a
    /// List of on-heap arrays, one per-vector (see {@code DefaultFieldWriter}).
    /// </summary>
    /// <param name = "state">the segment write state</param>
    /// <param name = "scorer">the flat vectors scorer used to score vectors at index-build time</param>
    public Lucene99FlatVectorsWriter(SegmentWriteState state, FlatVectorsScorer scorer) : this(state, scorer, DefaultFieldWriter.Create())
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
    public Lucene99FlatVectorsWriter(SegmentWriteState state, FlatVectorsScorer scorer, IOFunction<FieldInfo, FlatFieldVectorsWriter<object>> strategyFactory) : base(scorer)
    {
        segmentWriteState = state;
        fieldWriterFactory = strategyFactory;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.META_EXTENSION);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION);
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context);
            CodecUtil.WriteIndexHeader(meta, Lucene99FlatVectorsFormat.META_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene99FlatVectorsFormat.VECTOR_DATA_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw t;
        }
    }

    public override FlatFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        var newFieldWriter = fieldWriterFactory.Apply(fieldInfo);
        fields.Add(new FieldData(newFieldWriter, fieldInfo));
        return newFieldWriter;
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (var field in fields)
        {
            if (sortMap == null)
            {
                WriteField(field.FieldWriter(), field.FieldInfo(), maxDoc);
            }
            else
            {
                WriteSortingField(field.FieldWriter(), field.FieldInfo(), maxDoc, sortMap);
            }

            field.FieldWriter().Finish();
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
            total += field.FieldWriter().RamBytesUsed();
        }

        return total;
    }

    private static long AlignOutput(Lucene.Store.IndexOutput output, VectorEncoding encoding)
    {
        return output.AlignFilePointer(encoding switch
        {
            BYTE => sizeof(float),
            FLOAT32 => 64
        });
    }

    private void WriteField(FlatFieldVectorsWriter<object> fieldWriter, FieldInfo fieldInfo, int maxDoc)
    {
        // write vector values
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData, encoding);
        switch (encoding)
        {
            case BYTE:
                WriteByteVectors(fieldWriter);
            case FLOAT32:
                WriteFloat32Vectors(fieldWriter, fieldInfo);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, fieldWriter.GetDocsWithFieldSet());
    }

    private void WriteFloat32Vectors(FlatFieldVectorsWriter<object> fieldWriter, FieldInfo fieldInfo)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(float)).Order(ByteOrder.LittleEndian);
        foreach (object v in fieldWriter.GetVectors())
        {
            buffer.AsFloatBuffer().Put((float[])(v));
            vectorData.WriteBytes(buffer.Array, buffer.Array.Length);
        }
    }

    private void WriteByteVectors(FlatFieldVectorsWriter<object> fieldWriter)
    {
        foreach (object v in fieldWriter.GetVectors())
        {
            byte[] vector = (byte[])(v);
            vectorData.WriteBytes(vector, vector.Length);
        }
    }

    private void WriteSortingField(FlatFieldVectorsWriter<object> fieldWriter, FieldInfo fieldInfo, int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        var docsWithFieldSet = fieldWriter.GetDocsWithFieldSet();
        // new ord to old ord
        int[] ordMap = new int[docsWithFieldSet.Cardinality()];
        DocsWithFieldSet newDocsWithField = new DocsWithFieldSet();
        MapOldOrdToNewOrd(docsWithFieldSet, sortMap, null, ordMap, newDocsWithField);
        // write vector values
        VectorEncoding encoding = fieldInfo.GetVectorEncoding();
        long vectorDataOffset = AlignOutput(vectorData, encoding);
        switch (encoding)
        {
            case BYTE:
                WriteSortedByteVectors(fieldWriter, ordMap);
            case FLOAT32:
                WriteSortedFloat32Vectors(fieldWriter, fieldInfo, ordMap);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, newDocsWithField);
    }

    private void WriteSortedFloat32Vectors(FlatFieldVectorsWriter<object> fieldWriter, FieldInfo fieldInfo, int[] ordMap)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldInfo.GetVectorDimension() * sizeof(float)).Order(ByteOrder.LittleEndian);
        foreach (int ordinal in ordMap)
        {
            float[] vector = (float[])(fieldWriter.GetVectors()[ordinal]);
            buffer.AsFloatBuffer().Put(vector);
            vectorData.WriteBytes(buffer.Array, buffer.Array.Length);
        }
    }

    private void WriteSortedByteVectors(FlatFieldVectorsWriter<object> fieldWriter, int[] ordMap)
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
        long vectorDataOffset = AlignOutput(vectorData, encoding);
        // No need to use temporary file as we don't have to re-open for reading
        DocsWithFieldSet docsWithField = encoding switch
        {
            VectorEncoding.BYTE => WriteByteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState)),
            VectorEncoding.FLOAT32 => WriteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState))};
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, docsWithField);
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
            if (!(binaryValue.Length == byteVectorValues.Dimension() * (int)VectorEncoding.BYTE))
                Trace.Fail("binaryValue.length==byteVectorValues.Dimension()*VectorEncoding.BYTE.byteSize");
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
        Special.ByteBuffer buffer = Special.ByteBuffer.Allocate(floatVectorValues.Dimension() * (int)VectorEncoding.FLOAT32).Order(ByteOrder.LittleEndian);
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
    {
        private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DefaultFieldWriter));
        private readonly FieldInfo fieldInfo;
        private readonly DocsWithFieldSet docsWithField;
        private readonly IList<T> vectors;
        private bool finished;
        private int lastDocID = -1;
        private static FlatFieldVectorsWriter<object> Create(FieldInfo fieldInfo)
        {
            int dim = fieldInfo.GetVectorDimension();
            return fieldInfo.GetVectorEncoding() switch
            {
                BYTE => new AnonymousDefaultFieldWriter(fieldInfo, dim),
                FLOAT32 => new AnonymousDefaultFieldWriter1(fieldInfo, dim)};
        }

        private sealed class AnonymousDefaultFieldWriter : DefaultFieldWriter<byte[]>
        {
            public AnonymousFieldWriter(FieldInfo fieldInfo) : base(fieldInfo)
            {
            }

            public override byte[] CopyValue(byte[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }

            private readonly Lucene.Index.FieldInfo fieldInfo;
            private readonly int dim;
            public AnonymousDefaultFieldWriter(Lucene.Index.FieldInfo fieldInfo, int dim) : base(fieldInfo)
            {
                this.fieldInfo = fieldInfo;
                this.dim = dim;
            }
        }

        private sealed class AnonymousDefaultFieldWriter1 : DefaultFieldWriter<float[]>
        {
            public AnonymousFieldWriter1(FieldInfo fieldInfo) : base(fieldInfo)
            {
            }

            public override float[] CopyValue(float[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }

            private readonly Lucene.Index.FieldInfo fieldInfo;
            private readonly int dim;
            public AnonymousDefaultFieldWriter1(Lucene.Index.FieldInfo fieldInfo, int dim) : base(fieldInfo)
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

            if (!(docID > lastDocID))
                Trace.Fail("docID>lastDocID");
            T copy = CopyValue(vectorValue);
            docsWithField.Add(docID);
            vectors.Add(copy);
            lastDocID = docID;
        }

        public override long RamBytesUsed()
        {
            long size = SHALLOW_RAM_BYTES_USED;
            if (vectors.Count == 0)
                return size;
            return size + docsWithField.RamBytesUsed() + (long)(vectors.Count) * (RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) + (long)(vectors.Count) * fieldInfo.GetVectorDimension() * (int)fieldInfo.GetVectorEncoding();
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