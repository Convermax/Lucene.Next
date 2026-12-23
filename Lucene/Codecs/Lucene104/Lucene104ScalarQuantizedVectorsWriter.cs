using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;
using static Lucene.Index.VectorSimilarityFunction;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.RamUsageEstimator;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

namespace Lucene.Codecs.Lucene104;
public class Lucene104ScalarQuantizedVectorsWriter : FlatVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = ShallowSizeOfInstance(typeof(Lucene104ScalarQuantizedVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly IList<FieldWriter> fields = new List<FieldWriter>();
    private readonly Lucene.Store.IndexOutput meta, vectorData;
    private readonly ScalarEncoding encoding;
    private readonly FlatVectorsWriter rawVectorDelegate;
    private bool finished;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene104ScalarQuantizedVectorsWriter(SegmentWriteState state, ScalarEncoding encoding, FlatVectorsWriter rawVectorDelegate, Lucene104ScalarQuantizedVectorScorer vectorsScorer) : base(vectorsScorer)
    {
        this.encoding = encoding;
        this.segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.META_EXTENSION);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.VECTOR_DATA_EXTENSION);
        this.rawVectorDelegate = rawVectorDelegate;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context);
            CodecUtil.WriteIndexHeader(meta, Lucene104ScalarQuantizedVectorsFormat.META_CODEC_NAME, Lucene104ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene104ScalarQuantizedVectorsFormat.VECTOR_DATA_CODEC_NAME, Lucene104ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override FlatFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        FlatFieldVectorsWriter rawVectorDelegate = this.rawVectorDelegate.AddField(fieldInfo);
        if (fieldInfo.GetVectorEncoding().IsFloatingPoint())
        {
            FieldWriter fieldWriter = FieldWriter.Create(fieldInfo, rawVectorDelegate);
            fields.Add(fieldWriter);
            return fieldWriter;
        }

        return rawVectorDelegate;
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        rawVectorDelegate.Flush(maxDoc, sortMap);
        foreach (FieldWriter field in fields)
        {
            float[] clusterCenter = field.ComputeCentroid();
            if (segmentWriteState.infoStream.IsEnabled(QUANTIZED_VECTOR_COMPONENT))
            {
                segmentWriteState.infoStream.Message(QUANTIZED_VECTOR_COMPONENT, "Vectors' count:" + field.GetVectors().Count);
            }

            OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(field.fieldInfo.GetVectorSimilarityFunction());
            if (sortMap == null)
            {
                WriteField(field, clusterCenter, maxDoc, quantizer);
            }
            else
            {
                WriteSortingField(field, clusterCenter, maxDoc, sortMap, quantizer);
            }

            field.Finish();
        }
    }

    private void WriteField(FieldWriter fieldData, float[] clusterCenter, int maxDoc, OptimizedScalarQuantizer quantizer)
    {
        // write vector values
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        WriteVectors(fieldData, clusterCenter, quantizer);
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        float centroidDp = !fieldData.GetVectors().IsEmpty() ? VectorUtil.DotProduct(clusterCenter, clusterCenter) : 0;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, clusterCenter, centroidDp, fieldData.GetDocsWithFieldSet());
    }

    private void WriteVectors(FieldWriter fieldData, float[] clusterCenter, OptimizedScalarQuantizer scalarQuantizer)
    {
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(fieldData.fieldInfo.GetVectorDimension())];
        byte[] vector = encoding switch
        {
            UNSIGNED_BYTE or SEVEN_BIT => scratch,
            PACKED_NIBBLE or SINGLE_BIT_QUERY_NIBBLE or DIBIT_QUERY_NIBBLE => new byte[encoding.GetDocPackedLength(scratch.Length)]
        };
        for (int i = 0; i < fieldData.GetVectors().Count; i++)
        {
            OptimizedScalarQuantizer.QuantizationResult corrections = scalarQuantizer.ScalarQuantize(fieldData.FloatVectorValue(i), scratch, encoding.GetBits(), clusterCenter);
            switch (encoding)
            {
                case PACKED_NIBBLE:
                    OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, vector);
                    break;
                case SINGLE_BIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.PackAsBinary(scratch, vector);
                    break;
                case DIBIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.TransposeDibit(scratch, vector);
                    break;
                case UNSIGNED_BYTE:
                case SEVEN_BIT:
                {
                    }
                    break;
            }

            vectorData.WriteBytes(vector, vector.Length);
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.lowerInterval));
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.upperInterval));
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.additionalCorrection));
            vectorData.WriteInt(corrections.quantizedComponentSum);
        }
    }

    private void WriteSortingField(FieldWriter fieldData, float[] clusterCenter, int maxDoc, Lucene.Index.Sorter.DocMap sortMap, OptimizedScalarQuantizer scalarQuantizer)
    {
        int[] ordMap = new int[fieldData.GetDocsWithFieldSet().Cardinality()]; // new ord to old ord
        DocsWithFieldSet newDocsWithField = new DocsWithFieldSet();
        MapOldOrdToNewOrd(fieldData.GetDocsWithFieldSet(), sortMap, null, ordMap, newDocsWithField);
        // write vector values
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        WriteSortedVectors(fieldData, clusterCenter, ordMap, scalarQuantizer);
        long quantizedVectorLength = vectorData.GetFilePointer() - vectorDataOffset;
        float centroidDp = VectorUtil.DotProduct(clusterCenter, clusterCenter);
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, quantizedVectorLength, clusterCenter, centroidDp, newDocsWithField);
    }

    private void WriteSortedVectors(FieldWriter fieldData, float[] clusterCenter, int[] ordMap, OptimizedScalarQuantizer scalarQuantizer)
    {
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(fieldData.fieldInfo.GetVectorDimension())];
        byte[] vector = encoding switch
        {
            UNSIGNED_BYTE or SEVEN_BIT => scratch,
            PACKED_NIBBLE or SINGLE_BIT_QUERY_NIBBLE or DIBIT_QUERY_NIBBLE => new byte[encoding.GetDocPackedLength(scratch.Length)]
        };
        foreach (int ordinal in ordMap)
        {
            OptimizedScalarQuantizer.QuantizationResult corrections = scalarQuantizer.ScalarQuantize(fieldData.FloatVectorValue(ordinal), scratch, encoding.GetBits(), clusterCenter);
            switch (encoding)
            {
                case PACKED_NIBBLE:
                    OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, vector);
                    break;
                case SINGLE_BIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.PackAsBinary(scratch, vector);
                    break;
                case DIBIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.TransposeDibit(scratch, vector);
                    break;
                case UNSIGNED_BYTE:
                case SEVEN_BIT:
                {
                }
                    break;
            }

            vectorData.WriteBytes(vector, vector.Length);
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.lowerInterval));
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.upperInterval));
            vectorData.WriteInt(FloatUtils.FloatToIntBits(corrections.additionalCorrection));
            vectorData.WriteInt(corrections.quantizedComponentSum);
        }
    }

    private void WriteMeta(FieldInfo field, int maxDoc, long vectorDataOffset, long vectorDataLength, float[] clusterCenter, float centroidDp, DocsWithFieldSet docsWithField)
    {
        meta.WriteInt(field.number);
        meta.WriteInt(field.GetVectorEncoding().Ordinal());
        meta.WriteInt(field.GetVectorSimilarityFunction().Ordinal());
        meta.WriteVInt(field.GetVectorDimension());
        meta.WriteVLong(vectorDataOffset);
        meta.WriteVLong(vectorDataLength);
        int count = docsWithField.Cardinality();
        meta.WriteVInt(count);
        if (count > 0)
        {
            meta.WriteVInt(encoding.GetWireNumber());
            ByteBuffer buffer = ByteBuffer.Allocate(field.GetVectorDimension() * sizeof(float)).Order(ByteOrder.LittleEndian);
            buffer.AsSingleBuffer().Put(clusterCenter);
            meta.WriteBytes(buffer.Array, buffer.Capacity);
            meta.WriteInt(FloatUtils.FloatToIntBits(centroidDp));
        }

        OrdToDocDISIReaderConfiguration.WriteStoredMeta(DIRECT_MONOTONIC_BLOCK_SHIFT, meta, vectorData, count, maxDoc, docsWithField);
    }

    public override void Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("already finished");
        }

        finished = true;
        rawVectorDelegate.Finish();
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

    private QuantizedByteVectorValues MergedQuantizedVectorValues(FieldInfo fieldInfo, MergeState mergeState, float[] centroid)
    {
        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction());
        FloatVectorValues vectorValues = fieldInfo.GetVectorEncoding() == VectorEncoding.FLOAT16 ? new Float16AsFloatVectorValues(MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState)) : MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
        if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
        {
            vectorValues = new NormalizedFloatVectorValues(vectorValues);
        }

        return new QuantizedFloatVectorValues(vectorValues, quantizer, encoding, centroid);
    }

    public override void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState)
    {
        // Don't need access to the random vectors, we can just use the merged
        rawVectorDelegate.MergeOneFlatVectorField(fieldInfo, mergeState);
        if (fieldInfo.GetVectorEncoding().IsFloatingPoint() == false)
        {
            return;
        }

        float[] centroid;
        float[] mergedCentroid = new float[fieldInfo.GetVectorDimension()];
        int vectorCount = MergeAndRecalculateCentroids(mergeState, fieldInfo, mergedCentroid);
        centroid = mergedCentroid;
        if (segmentWriteState.infoStream.IsEnabled(QUANTIZED_VECTOR_COMPONENT))
        {
            segmentWriteState.infoStream.Message(QUANTIZED_VECTOR_COMPONENT, "Vectors' count:" + vectorCount);
        }

        QuantizedByteVectorValues quantizedVectorValues = MergedQuantizedVectorValues(fieldInfo, mergeState, centroid);
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        DocsWithFieldSet docsWithField = WriteVectorData(vectorData, quantizedVectorValues);
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        float centroidDp = docsWithField.Cardinality() > 0 ? VectorUtil.DotProduct(centroid, centroid) : 0;
        WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, centroid, centroidDp, docsWithField);
    }

    internal static DocsWithFieldSet WriteVectorData(Lucene.Store.IndexOutput output, QuantizedByteVectorValues quantizedByteVectorValues)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        KnnVectorValues.DocIndexIterator iterator = quantizedByteVectorValues.GetEnumerator();
        for (int docV = iterator.NextDoc(); docV != NO_MORE_DOCS; docV = iterator.NextDoc())
        {
            // write vector
            byte[] binaryValue = quantizedByteVectorValues.VectorValue(iterator.Index());
            output.WriteBytes(binaryValue, binaryValue.Length);
            OptimizedScalarQuantizer.QuantizationResult corrections = quantizedByteVectorValues.GetCorrectiveTerms(iterator.Index());
            output.WriteInt(FloatUtils.FloatToIntBits(corrections.lowerInterval));
            output.WriteInt(FloatUtils.FloatToIntBits(corrections.upperInterval));
            output.WriteInt(FloatUtils.FloatToIntBits(corrections.additionalCorrection));
            output.WriteInt(corrections.quantizedComponentSum);
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    internal static DocsWithFieldSet WriteBinarizedQueryData(QuantizedByteVectorValues quantizedByteVectorValues, ScalarEncoding encoding, Lucene.Store.IndexOutput binarizedQueryData, FloatVectorValues floatVectorValues, OptimizedScalarQuantizer binaryQuantizer)
    {
        if (encoding.IsAsymmetric() == false)
        {
            throw new ArgumentException("encoding and queryEncoding must be different");
        }

        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        int discretizedDims = encoding.GetDiscreteDimensions(floatVectorValues.Dimension());
        byte[] quantizationScratch = new byte[discretizedDims];
        byte[] toQuery = new byte[encoding.GetQueryPackedLength(discretizedDims)];
        KnnVectorValues.DocIndexIterator iterator = floatVectorValues.GetEnumerator();
        for (int docV = iterator.NextDoc(); docV != NO_MORE_DOCS; docV = iterator.NextDoc())
        {
            // write index vector
            OptimizedScalarQuantizer.QuantizationResult r = binaryQuantizer.ScalarQuantize(floatVectorValues.VectorValue(iterator.Index()), quantizationScratch, encoding.GetQueryBits(), quantizedByteVectorValues.GetCentroid());
            docsWithField.Add(docV);
            // pack and store the 4bit query vector
            TransposeHalfByte(quantizationScratch, toQuery);
            binarizedQueryData.WriteBytes(toQuery, toQuery.Length);
            binarizedQueryData.WriteInt(FloatUtils.FloatToIntBits(r.lowerInterval));
            binarizedQueryData.WriteInt(FloatUtils.FloatToIntBits(r.upperInterval));
            binarizedQueryData.WriteInt(FloatUtils.FloatToIntBits(r.additionalCorrection));
            binarizedQueryData.WriteInt(r.quantizedComponentSum);
        }

        return docsWithField;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, vectorData, rawVectorDelegate);
    }

    internal static float[] GetCentroid(KnnVectorsReader vectorsReader, string fieldName)
    {
        vectorsReader = vectorsReader.UnwrapReaderForField(fieldName);
        if (vectorsReader is Lucene104ScalarQuantizedVectorsReader reader)
        {
            return reader.GetCentroid(fieldName);
        }

        return null;
    }

    /// <summary>
    /// Returns the reader's floating-point vectors viewed as fp32, inflating fp16 on read, or null
    /// when the field is absent from this reader or is byte-encoded.
    /// </summary>
    private static FloatVectorValues FloatingPointVectorValues(KnnVectorsReader reader, FieldInfo fieldInfo)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case VectorEncoding.FLOAT32:
                return reader.GetFloatVectorValues(fieldInfo.name);
            case VectorEncoding.FLOAT16:
                Float16VectorValues f16 = reader.GetFloat16VectorValues(fieldInfo.name);
                return f16 == null ? null : new Float16AsFloatVectorValues(f16);
            default:
                return null;
        }
    }

    internal static int MergeAndRecalculateCentroids(MergeState mergeState, FieldInfo fieldInfo, float[] mergedCentroid)
    {
        bool recalculate = false;
        int totalVectorCount = 0;
        for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
        {
            KnnVectorsReader knnVectorsReader = mergeState.knnVectorsReaders[i];
            if (knnVectorsReader == null)
            {
                continue;
            }

            KnnVectorValues values = FloatingPointVectorValues(knnVectorsReader, fieldInfo);
            if (values == null)
            {
                continue;
            }

            int vectorCount = values.Size();
            if (vectorCount == 0)
            {
                continue;
            }

            float[] centroid = GetCentroid(knnVectorsReader, fieldInfo.name);

            totalVectorCount += vectorCount;
            // If there aren't centroids, or previously clustered with more than one cluster
            // or if there are deleted docs, we must recalculate the centroid
            if (centroid == null || mergeState.liveDocs[i] != null)
            {
                recalculate = true;
                break;
            }

            for (int j = 0; j < centroid.Length; j++)
            {
                mergedCentroid[j] += centroid[j] * vectorCount;
            }
        }

        if (totalVectorCount == 0)
        {
            return 0;
        }
        else if (recalculate)
        {
            return CalculateCentroid(mergeState, fieldInfo, mergedCentroid);
        }
        else
        {
            for (int j = 0; j < mergedCentroid.Length; j++)
            {
                mergedCentroid[j] = mergedCentroid[j] / totalVectorCount;
            }

            if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
            {
                VectorUtil.L2normalize(mergedCentroid);
            }

            return totalVectorCount;
        }
    }

    internal static int CalculateCentroid(MergeState mergeState, FieldInfo fieldInfo, float[] centroid)
    {
        if (!(fieldInfo.GetVectorEncoding().IsFloatingPoint()))
            throw new InvalidOperationException("fieldInfo.GetVectorEncoding().IsFloatingPoint()");
        // clear out the centroid
        DummyArrays.Fill(centroid, 0);
        int count = 0;
        for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
        {
            KnnVectorsReader knnVectorsReader = mergeState.knnVectorsReaders[i];
            if (knnVectorsReader == null)
                continue;
            count += AccumulateCentroid(knnVectorsReader, fieldInfo, centroid);
        }

        if (count == 0)
        {
            return count;
        }

        for (int i = 0; i < centroid.Length; i++)
        {
            centroid[i] /= count;
        }

        if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
        {
            VectorUtil.L2normalize(centroid);
        }

        return count;
    }

    private static int AccumulateCentroid(KnnVectorsReader reader, FieldInfo fieldInfo, float[] centroid)
    {
        FloatVectorValues vectorValues = FloatingPointVectorValues(reader, fieldInfo);
        if (vectorValues == null)
        {
            return 0;
        }

        int count = 0;
        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
        for (int doc = iterator.NextDoc(); doc != NO_MORE_DOCS; doc = iterator.NextDoc())
        {
            count++;
            float[] vector = vectorValues.VectorValue(iterator.Index());
            for (int j = 0; j < vector.Length; j++)
            {
                centroid[j] += vector[j];
            }
        }

        return count;
    }

    public override long RamBytesUsed()
    {
        long total = SHALLOW_RAM_BYTES_USED;
        // The rawVectorDelegate tracks all vector data for both byte and float32 fields.
        // For byte vector fields (which bypass our FieldWriter), this is the only accounting.
        // For float32 fields, this covers the flat vector data; our FieldWriter adds the
        // quantization-specific overhead (magnitudes, dimensionSums) on top.
        total += rawVectorDelegate.RamBytesUsed();
        foreach (FieldWriter field in fields)
        {
            // quantizationOverheadBytesUsed() intentionally excludes flatFieldVectorsWriter
            // because rawVectorDelegate.ramBytesUsed() already accounts for all flat vector
            // data at the writer level. Calling field.ramBytesUsed() here would double-count.
            total += field.QuantizationOverheadBytesUsed();
        }

        return total;
    }

    // Java's FieldWriter<?>
    internal interface FieldWriter : FlatFieldVectorsWriter
    {
        FieldInfo fieldInfo { get; }
        float[] FloatVectorValue(int ord);
        float[] ComputeCentroid();
        long QuantizationOverheadBytesUsed();

        static FieldWriter Create(FieldInfo fieldInfo, FlatFieldVectorsWriter flatFieldVectorsWriter)
        {
            return fieldInfo.GetVectorEncoding() switch
            {
                VectorEncoding.BYTE => throw new NotSupportedException("Byte Vectors aren't supported"),
                VectorEncoding.FLOAT32 => new Float32FieldWriter(fieldInfo, (FlatFieldVectorsWriter<float[]>)flatFieldVectorsWriter),
                VectorEncoding.FLOAT16 => new Float16FieldWriter(fieldInfo, (FlatFieldVectorsWriter<short[]>)flatFieldVectorsWriter)
            };
        }
    }

    internal abstract class FieldWriter<T> : FlatFieldVectorsWriter<T>, FieldWriter
        where T : class
    {
        private static readonly long SHALLOW_SIZE = ShallowSizeOfInstance(typeof(FieldWriter<T>));
        protected readonly FieldInfo fieldInfo;
        FieldInfo FieldWriter.fieldInfo => fieldInfo;
        internal bool finished;
        protected readonly FlatFieldVectorsWriter<T> flatFieldVectorsWriter;
        internal readonly float[] dimensionSums;
        private readonly FloatArrayList magnitudes = new FloatArrayList();
        protected readonly int dim;

        internal FieldWriter(FieldInfo fieldInfo, FlatFieldVectorsWriter<T> flatFieldVectorsWriter)
        {
            this.fieldInfo = fieldInfo;
            this.flatFieldVectorsWriter = flatFieldVectorsWriter;
            this.dim = fieldInfo.GetVectorDimension();
            this.dimensionSums = new float[dim];
        }

        public override IList<T> GetVectors()
        {
            return flatFieldVectorsWriter.GetVectors();
        }

        public override T CopyValue(T vectorValue)
        {
            throw new NotSupportedException();
        }

        public override DocsWithFieldSet GetDocsWithFieldSet()
        {
            return flatFieldVectorsWriter.GetDocsWithFieldSet();
        }

        public override void Finish()
        {
            if (finished)
            {
                return;
            }

            if (!(flatFieldVectorsWriter.IsFinished()))
                throw new InvalidOperationException("flatFieldVectorsWriter.IsFinished()");
            finished = true;
        }

        public override bool IsFinished()
        {
            return finished && flatFieldVectorsWriter.IsFinished();
        }

        /// <summary>
        /// The ordinal's stored vector as fp32, ready for quantization. Scaled to unit length for
        /// COSINE. DOT_PRODUCT vectors are expected to already be unit length.
        /// </summary>
        public abstract float[] FloatVectorValue(int ord);

        /// <summary>
        /// Adds {@code vector} to the centroid sums, unit-scaled when COSINE, and caches its magnitude
        /// for {@link #scaleToUnitLength}.
        /// </summary>
        protected void Accumulate(float[] vector)
        {
            if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
            {
                float dp = VectorUtil.DotProduct(vector, vector);
                float divisor = (float)(Math.Sqrt(dp));
                magnitudes.Add(divisor);
                for (int i = 0; i < vector.Length; i++)
                {
                    dimensionSums[i] += (vector[i] / divisor);
                }
            }
            else
            {
                for (int i = 0; i < vector.Length; i++)
                {
                    dimensionSums[i] += vector[i];
                }
            }
        }

        /// <summary>
        /// Returns the mean of the accumulated vectors, unit-length for COSINE, used as the quantization
        /// centroid. All zeroes when no vectors were added.
        /// </summary>
        public float[] ComputeCentroid()
        {
            float[] centroid = new float[dim];
            int vectorCount = GetVectors().Count;
            if (vectorCount > 0)
            {
                for (int i = 0; i < dim; i++)
                {
                    centroid[i] = dimensionSums[i] / vectorCount;
                }

                if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
                {
                    VectorUtil.L2normalize(centroid);
                }
            }

            return centroid;
        }

        /// <summary>
        /// Writes {@code src} into {@code dst} scaled to unit length, using the magnitude cached for
        /// {@code ord}. The two arrays may be the same.
        /// </summary>
        protected void ScaleToUnitLength(float[] src, float[] dst, int ord)
        {
            float magnitude = magnitudes.Get(ord);
            for (int i = 0; i < src.Length; i++)
            {
                dst[i] = src[i] / magnitude;
            }
        }

        /// <summary>
        /// Returns the RAM usage of quantization-specific state only (magnitudes, dimensionSums, shallow
        /// object overhead). The underlying flat vector data is tracked separately by the
        /// rawVectorDelegate at the writer level to avoid double-counting.
        /// </summary>
        public virtual long QuantizationOverheadBytesUsed()
        {
            long size = SHALLOW_SIZE;
            size += magnitudes.RamBytesUsed();
            size += RamUsageEstimator.SizeOf(dimensionSums);
            return size;
        }

        public override long RamBytesUsed()
        {
            long size = QuantizationOverheadBytesUsed();
            size += flatFieldVectorsWriter.RamBytesUsed();
            return size;
        }
    }

    private class Float32FieldWriter : FieldWriter<float[]>
    {
        private readonly float[] normalized;

        internal Float32FieldWriter(FieldInfo fieldInfo, FlatFieldVectorsWriter<float[]> flatFieldVectorsWriter) : base(fieldInfo, flatFieldVectorsWriter)
        {
            this.normalized = new float[dim];
        }

        public override void AddValue(int docID, float[] vectorValue)
        {
            flatFieldVectorsWriter.AddValue(docID, vectorValue);
            Accumulate(vectorValue);
        }

        public override float[] FloatVectorValue(int ord)
        {
            float[] vector = flatFieldVectorsWriter.GetVectors()[ord];
            if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
            {
                ScaleToUnitLength(vector, normalized, ord);
                return normalized;
            }

            return vector;
        }

        public override long QuantizationOverheadBytesUsed()
        {
            return base.QuantizationOverheadBytesUsed() + RamUsageEstimator.SizeOf(normalized);
        }
    }

    private class Float16FieldWriter : FieldWriter<short[]>
    {
        private readonly float[] inflated;

        internal Float16FieldWriter(FieldInfo fieldInfo, FlatFieldVectorsWriter<short[]> flatFieldVectorsWriter) : base(fieldInfo, flatFieldVectorsWriter)
        {
            this.inflated = new float[dim];
        }

        public override void AddValue(int docID, short[] vectorValue)
        {
            flatFieldVectorsWriter.AddValue(docID, vectorValue);
            Inflate(vectorValue);
            Accumulate(inflated);
        }

        public override float[] FloatVectorValue(int ord)
        {
            Inflate(flatFieldVectorsWriter.GetVectors()[ord]);
            if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
            {
                ScaleToUnitLength(inflated, inflated, ord);
            }

            return inflated;
        }

        /// <summary>
        /// Inflates an fp16 vector into {@link #inflated}.
        /// </summary>
        private void Inflate(short[] vectorValue)
        {
            for (int i = 0; i < vectorValue.Length; i++)
            {
                inflated[i] = FloatUtils.Float16ToFloat(vectorValue[i]);
            }
        }

        public override long QuantizationOverheadBytesUsed()
        {
            return base.QuantizationOverheadBytesUsed() + RamUsageEstimator.SizeOf(inflated);
        }
    }

    internal class QuantizedFloatVectorValues : QuantizedByteVectorValues
    {
        private OptimizedScalarQuantizer.QuantizationResult corrections;
        private readonly byte[] quantized;
        private readonly byte[] packed;
        private readonly float[] centroid;
        private readonly float centroidDP;
        private readonly FloatVectorValues values;
        private readonly OptimizedScalarQuantizer quantizer;
        private readonly ScalarEncoding encoding;
        private int lastOrd = -1;
        internal QuantizedFloatVectorValues(FloatVectorValues @delegate, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, float[] centroid)
        {
            this.values = @delegate;
            this.quantizer = quantizer;
            this.encoding = encoding;
            this.quantized = new byte[encoding.GetDiscreteDimensions(@delegate.Dimension())];
            this.packed = encoding switch
            {
                UNSIGNED_BYTE or SEVEN_BIT => this.quantized,
                PACKED_NIBBLE or SINGLE_BIT_QUERY_NIBBLE or DIBIT_QUERY_NIBBLE => new byte[encoding.GetDocPackedLength(quantized.Length)]
            };
            this.centroid = centroid;
            this.centroidDP = VectorUtil.DotProduct(centroid, centroid);
        }

        public override OptimizedScalarQuantizer.QuantizationResult GetCorrectiveTerms(int ord)
        {
            if (ord != lastOrd)
            {
                throw new InvalidOperationException("attempt to retrieve corrective terms for different ord " + ord + " than the quantization was done for: " + lastOrd);
            }

            return corrections;
        }

        public override byte[] VectorValue(int ord)
        {
            if (ord != lastOrd)
            {
                Quantize(ord);
                lastOrd = ord;
            }

            return packed;
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override OptimizedScalarQuantizer GetQuantizer()
        {
            throw new NotSupportedException();
        }

        public override ScalarEncoding GetScalarEncoding()
        {
            return encoding;
        }

        public override float[] GetCentroid()
        {
            return centroid;
        }

        public override float GetCentroidDP()
        {
            return centroidDP;
        }

        public override int Size()
        {
            return values.Size();
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }

        public override VectorScorer Scorer(short[] target)
        {
            throw new NotSupportedException();
        }

        public override QuantizedByteVectorValues Copy()
        {
            return new QuantizedFloatVectorValues(values.Copy(), quantizer, encoding, centroid);
        }

        private void Quantize(int ord)
        {
            corrections = quantizer.ScalarQuantize(values.VectorValue(ord), quantized, encoding.GetBits(), centroid);
            switch (encoding)
            {
                case PACKED_NIBBLE:
                    OffHeapScalarQuantizedVectorValues.PackNibbles(quantized, packed);
                    break;
                case SINGLE_BIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.PackAsBinary(quantized, packed);
                    break;
                case DIBIT_QUERY_NIBBLE:
                    OptimizedScalarQuantizer.TransposeDibit(quantized, packed);
                    break;
                case UNSIGNED_BYTE:
                case SEVEN_BIT:
                {
                }
                    break;
            }
        }

        public override DocIndexIterator GetEnumerator()
        {
            return values.GetEnumerator();
        }

        public override int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }
    }

    /// <summary>
    /// Exposes a {@link Float16VectorValues} as {@link FloatVectorValues}, inflating fp16 to fp32 on
    /// read, so the merge path can reuse the fp32 quantization classes.
    /// </summary>
    internal sealed class Float16AsFloatVectorValues : FloatVectorValues
    {
        private readonly Float16VectorValues values;
        private readonly float[] floatVector;

        internal Float16AsFloatVectorValues(Float16VectorValues values)
        {
            this.values = values;
            this.floatVector = new float[values.Dimension()];
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public override float[] VectorValue(int ord)
        {
            short[] v = values.VectorValue(ord);
            for (int i = 0; i < v.Length; i++)
            {
                floatVector[i] = FloatUtils.Float16ToFloat(v[i]);
            }

            return floatVector;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return values.GetEnumerator();
        }

        public override Float16AsFloatVectorValues Copy()
        {
            return new Float16AsFloatVectorValues(values.Copy());
        }
    }

    internal sealed class NormalizedFloatVectorValues : FloatVectorValues
    {
        private readonly FloatVectorValues values;
        private readonly float[] normalizedVector;
        internal NormalizedFloatVectorValues(FloatVectorValues values)
        {
            this.values = values;
            this.normalizedVector = new float[values.Dimension()];
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public override float[] VectorValue(int ord)
        {
            Array.Copy(values.VectorValue(ord), 0, normalizedVector, 0, normalizedVector.Length);
            VectorUtil.L2normalize(normalizedVector);
            return normalizedVector;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return values.GetEnumerator();
        }

        public override NormalizedFloatVectorValues Copy()
        {
            return new NormalizedFloatVectorValues(values.Copy());
        }
    }
}
