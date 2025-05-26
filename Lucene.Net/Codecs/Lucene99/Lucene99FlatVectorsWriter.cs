using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99FlatVectorsFormat;
using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsWriter : FlatVectorsWriter
{
    private static readonly long SHALLLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly Org.Apache.Lucene.Store.IndexOutput meta, vectorData;
    private readonly IList<FieldWriter<object>> fields = new List();
    private bool finished;
    public Lucene99FlatVectorsWriter(SegmentWriteState state, FlatVectorsScorer scorer) : base(scorer)
    {
        segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.META_EXTENSION);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION);
        bool success = false;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context);
            CodecUtil.WriteIndexHeader(meta, Lucene99FlatVectorsFormat.META_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene99FlatVectorsFormat.VECTOR_DATA_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    public override FlatFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
    {
        FieldWriter<object> newField = FieldWriter.Create(fieldInfo);
        fields.Add(newField);
        return newField;
    }

    public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (FieldWriter<object> field in fields)
        {
            if (sortMap == null)
            {
                WriteField(field, maxDoc);
            }
            else
            {
                WriteSortingField(field, maxDoc, sortMap);
            }

            field.Finish();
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
        long total = SHALLLOW_RAM_BYTES_USED;
        foreach (FieldWriter<object> field in fields)
        {
            total += field.RamBytesUsed();
        }

        return total;
    }

    private void WriteField(FieldWriter<object> fieldData, int maxDoc)
    {
        // write vector values
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        switch (fieldData.fieldInfo.GetVectorEncoding())
        {
            case BYTE:
                WriteByteVectors(fieldData);
            case FLOAT32:
                WriteFloat32Vectors(fieldData);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, fieldData.docsWithField);
    }

    private void WriteFloat32Vectors(FieldWriter<object> fieldData)
    {
        ByteBuffer buffer = ByteBuffer.Allocate(fieldData.dim * sizeof(float)).Order(ByteOrder.LITTLE_ENDIAN);
        foreach (object v in fieldData.vectors)
        {
            buffer.AsFloatBuffer().Put((float[])(v));
            vectorData.WriteBytes(buffer.Array(), buffer.Array().length);
        }
    }

    private void WriteByteVectors(FieldWriter<object> fieldData)
    {
        foreach (object v in fieldData.vectors)
        {
            byte[] vector = (byte[])(v);
            vectorData.WriteBytes(vector, vector.Length);
        }
    }

    private void WriteSortingField(FieldWriter<object> fieldData, int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        // new ord to old ord
        int[] ordMap = new int[fieldData.docsWithField.Cardinality()];
        DocsWithFieldSet newDocsWithField = new DocsWithFieldSet();
        MapOldOrdToNewOrd(fieldData.docsWithField, sortMap, null, ordMap, newDocsWithField);
        // write vector values
        long vectorDataOffset = fieldData.fieldInfo.GetVectorEncoding() switch
        {
            BYTE => WriteSortedByteVectors(fieldData, ordMap),
            FLOAT32 => WriteSortedFloat32Vectors(fieldData, ordMap)};
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, newDocsWithField);
    }

    private long WriteSortedFloat32Vectors(FieldWriter<object> fieldData, int[] ordMap)
    {
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        ByteBuffer buffer = ByteBuffer.Allocate(fieldData.dim * sizeof(float)).Order(ByteOrder.LITTLE_ENDIAN);
        foreach (int ordinal in ordMap)
        {
            float[] vector = (float[])(fieldData.vectors[ordinal]);
            buffer.AsFloatBuffer().Put(vector);
            vectorData.WriteBytes(buffer.Array(), buffer.Array().length);
        }

        return vectorDataOffset;
    }

    private long WriteSortedByteVectors(FieldWriter<object> fieldData, int[] ordMap)
    {
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        foreach (int ordinal in ordMap)
        {
            byte[] vector = (byte[])(fieldData.vectors[ordinal]);
            vectorData.WriteBytes(vector, vector.Length);
        }

        return vectorDataOffset;
    }

    public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        // Since we know we will not be searching for additional indexing, we can just write the
        // the vectors directly to the new segment.
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        // No need to use temporary file as we don't have to re-open for reading
        DocsWithFieldSet docsWithField = fieldInfo.GetVectorEncoding() switch
        {
            BYTE => WriteByteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState)),
            FLOAT32 => WriteVectorData(vectorData, KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState))};
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, docsWithField);
    }

    public override CloseableRandomVectorScorerSupplier MergeOneFieldToIndex(FieldInfo fieldInfo, MergeState mergeState)
    {
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        Org.Apache.Lucene.Store.IndexOutput tempVectorData = segmentWriteState.directory.CreateTempOutput(vectorData.GetName(), "temp", segmentWriteState.context);
        IndexInput vectorDataInput = null;
        bool success = false;
        try
        {
            // write the vector data to a temporary file
            DocsWithFieldSet docsWithField = fieldInfo.GetVectorEncoding() switch
            {
                BYTE => WriteByteVectorData(tempVectorData, KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState)),
                FLOAT32 => WriteVectorData(tempVectorData, KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState))};
            CodecUtil.WriteFooter(tempVectorData);
            IOUtils.Dispose(tempVectorData);
            // This temp file will be accessed in a random-access fashion to construct the HNSW graph.
            // Note: don't use the context from the state, which is a flush/merge context, not expecting
            // to perform random reads.
            vectorDataInput = segmentWriteState.directory.OpenInput(tempVectorData.GetName(), IOContext.DEFAULT.WithReadAdvice(ReadAdvice.RANDOM));
            // copy the temporary file vectors to the actual data file
            vectorData.CopyBytes(vectorDataInput, vectorDataInput.Length() - CodecUtil.FooterLength());
            CodecUtil.RetrieveChecksum(vectorDataInput);
            long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
            WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, docsWithField);
            success = true;
            IndexInput finalVectorDataInput = vectorDataInput;
            RandomVectorScorerSupplier randomVectorScorerSupplier = fieldInfo.GetVectorEncoding() switch
            {
                BYTE => vectorsScorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), new OffHeapByteVectorValues.DenseOffHeapVectorValues(fieldInfo.GetVectorDimension(), docsWithField.Cardinality(), finalVectorDataInput, fieldInfo.GetVectorDimension() * sizeof(byte), vectorsScorer, fieldInfo.GetVectorSimilarityFunction())),
                FLOAT32 => vectorsScorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), new OffHeapFloatVectorValues.DenseOffHeapVectorValues(fieldInfo.GetVectorDimension(), docsWithField.Cardinality(), finalVectorDataInput, fieldInfo.GetVectorDimension() * sizeof(float), vectorsScorer, fieldInfo.GetVectorSimilarityFunction()))};
            return new FlatCloseableRandomVectorScorerSupplier((() =>
            {
                IOUtils.Dispose(finalVectorDataInput);
                segmentWriteState.directory.DeleteFile(tempVectorData.GetName());
            }), docsWithField.Cardinality(), randomVectorScorerSupplier);
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(vectorDataInput, tempVectorData);
                IOUtils.DeleteFilesIgnoringExceptions(segmentWriteState.directory, tempVectorData.GetName());
            }
        }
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
    private static DocsWithFieldSet WriteByteVectorData(Org.Apache.Lucene.Store.IndexOutput output, ByteVectorValues byteVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        KnnVectorValues.DocIndexIterator iter = byteVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            byte[] binaryValue = byteVectorValues.VectorValue(iter.Index());
            if (!(binaryValue.Length == byteVectorValues.Dimension() * VectorEncoding.BYTE.byteSize))
                Debug.Fail("binaryValue.length==byteVectorValues.Dimension()*VectorEncoding.BYTE.byteSize");
            output.WriteBytes(binaryValue, binaryValue.Length);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    private static DocsWithFieldSet WriteVectorData(Org.Apache.Lucene.Store.IndexOutput output, FloatVectorValues floatVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        ByteBuffer buffer = ByteBuffer.Allocate(floatVectorValues.Dimension() * VectorEncoding.FLOAT32.byteSize).Order(ByteOrder.LITTLE_ENDIAN);
        KnnVectorValues.DocIndexIterator iter = floatVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            float[] value = floatVectorValues.VectorValue(iter.Index());
            buffer.AsFloatBuffer().Put(value);
            output.WriteBytes(buffer.Array(), buffer.Limit());
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, vectorData);
    }

    private abstract class FieldWriter<T> : FlatFieldVectorsWriter<T>
    {
        private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldWriter));
        private readonly FieldInfo fieldInfo;
        private readonly int dim;
        private readonly DocsWithFieldSet docsWithField;
        private readonly IList<T> vectors;
        private bool finished;
        private int lastDocID = -1;
        internal static FieldWriter<object> Create(FieldInfo fieldInfo)
        {
            int dim = fieldInfo.GetVectorDimension();
            return fieldInfo.GetVectorEncoding() switch
            {
                BYTE => new AnonymousFieldWriter(fieldInfo),
                FLOAT32 => new AnonymousFieldWriter1(fieldInfo)};
        }

        private sealed class AnonymousFieldWriter : Lucene99FlatVectorsWriter.FieldWriter<byte[]>
        {
            public override byte[] CopyValue(byte[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }
        }

        private sealed class AnonymousFieldWriter1 : Lucene99FlatVectorsWriter.FieldWriter<float[]>
        {
            public override float[] CopyValue(float[] value)
            {
                return ArrayUtil.CopyOfSubArray(value, 0, dim);
            }
        }

        internal FieldWriter(FieldInfo fieldInfo) : base()
        {
            this.fieldInfo = fieldInfo;
            this.dim = fieldInfo.GetVectorDimension();
            this.docsWithField = new DocsWithFieldSet();
            vectors = new List();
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
                Debug.Fail("docID>lastDocID");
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
            return size + docsWithField.RamBytesUsed() + (long)(vectors.Count) * (RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) + (long)(vectors.Count) * fieldInfo.GetVectorDimension() * fieldInfo.GetVectorEncoding().byteSize;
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

    internal sealed class FlatCloseableRandomVectorScorerSupplier : CloseableRandomVectorScorerSupplier
    {
        private readonly RandomVectorScorerSupplier supplier;
        private readonly IDisposable onClose;
        private readonly int numVectors;
        internal FlatCloseableRandomVectorScorerSupplier(IDisposable onClose, int numVectors, RandomVectorScorerSupplier supplier)
        {
            this.onClose = onClose;
            this.supplier = supplier;
            this.numVectors = numVectors;
        }

        public RandomVectorScorer Scorer(int ord)
        {
            return supplier.Scorer(ord);
        }

        public RandomVectorScorerSupplier Copy()
        {
            return supplier.Copy();
        }

        public void Dispose()
        {
            onClose.Dispose();
        }

        public int TotalVectorCount()
        {
            return numVectors;
        }
    }
}