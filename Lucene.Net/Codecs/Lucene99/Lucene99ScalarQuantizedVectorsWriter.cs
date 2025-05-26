using static Org.Apache.Lucene.Codecs.KnnVectorsWriter.MergedVectorValues;
using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99FlatVectorsFormat;
using Org.Apache.Lucene.Codecs.Lucene99;
using static Org.Apache.Lucene.Search.DocIdSetIterator;
using static Org.Apache.Lucene.Util.RamUsageEstimator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Quantization;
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
public sealed class Lucene99ScalarQuantizedVectorsWriter : FlatVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = ShallowSizeOfInstance(typeof(Lucene99ScalarQuantizedVectorsWriter));
    // Used for determining when merged quantiles shifted too far from individual segment quantiles.
    // When merging quantiles from various segments, we need to ensure that the new quantiles
    // are not exceptionally different from an individual segments quantiles.
    // This would imply that the quantization buckets would shift too much
    // for floating point values and justify recalculating the quantiles. This helps preserve
    // accuracy of the calculated quantiles, even in adversarial cases such as vector clustering.
    // This number was determined via empirical testing
    private static readonly float QUANTILE_RECOMPUTE_LIMIT = 32;
    // Used for determining if a new quantization state requires a re-quantization
    // for a given segment.
    // This ensures that in expectation 4/5 of the vector would be unchanged by requantization.
    // Furthermore, only those values where the value is within 1/5 of the centre of a quantization
    // bin will be changed. In these cases the error introduced by snapping one way or another
    // is small compared to the error introduced by quantization in the first place. Furthermore,
    // empirical testing showed that the relative error by not requantizing is small (compared to
    // the quantization error) and the condition is sensitive enough to detect all adversarial cases,
    // such as merging clustered data.
    private static readonly float REQUANTIZATION_LIMIT = 0.2F;
    private readonly SegmentWriteState segmentWriteState;
    private readonly IList<FieldWriter> fields = new List();
    private readonly Org.Apache.Lucene.Store.IndexOutput meta, quantizedVectorData;
    private readonly float confidenceInterval;
    private readonly FlatVectorsWriter rawVectorDelegate;
    private readonly byte bits;
    private readonly bool compress;
    private readonly int version;
    private bool finished;
    public Lucene99ScalarQuantizedVectorsWriter(SegmentWriteState state, float confidenceInterval, FlatVectorsWriter rawVectorDelegate, FlatVectorsScorer scorer) : this(state, Lucene99ScalarQuantizedVectorsFormat.VERSION_START, confidenceInterval, (byte)(7), false, rawVectorDelegate, scorer)
    {
        if (confidenceInterval != null && confidenceInterval == 0)
        {
            throw new ArgumentException("confidenceInterval cannot be set to zero");
        }
    }

    public Lucene99ScalarQuantizedVectorsWriter(SegmentWriteState state, float confidenceInterval, byte bits, bool compress, FlatVectorsWriter rawVectorDelegate, FlatVectorsScorer scorer) : this(state, Lucene99ScalarQuantizedVectorsFormat.VERSION_ADD_BITS, confidenceInterval, bits, compress, rawVectorDelegate, scorer)
    {
    }

    private Lucene99ScalarQuantizedVectorsWriter(SegmentWriteState state, int version, float confidenceInterval, byte bits, bool compress, FlatVectorsWriter rawVectorDelegate, FlatVectorsScorer scorer) : base(scorer)
    {
        this.confidenceInterval = confidenceInterval;
        this.bits = bits;
        this.compress = compress;
        this.version = version;
        segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99ScalarQuantizedVectorsFormat.META_EXTENSION);
        string quantizedVectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99ScalarQuantizedVectorsFormat.VECTOR_DATA_EXTENSION);
        this.rawVectorDelegate = rawVectorDelegate;
        bool success = false;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            quantizedVectorData = state.directory.CreateOutput(quantizedVectorDataFileName, state.context);
            CodecUtil.WriteIndexHeader(meta, Lucene99ScalarQuantizedVectorsFormat.META_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(quantizedVectorData, Lucene99ScalarQuantizedVectorsFormat.VECTOR_DATA_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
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
        FlatFieldVectorsWriter<object> rawVectorDelegate = this.rawVectorDelegate.AddField(fieldInfo);
        if (fieldInfo.GetVectorEncoding().Equals(VectorEncoding.FLOAT32))
        {
            if (bits <= 4 && fieldInfo.GetVectorDimension() % 2 != 0)
            {
                throw new ArgumentException("bits=" + bits + " is not supported for odd vector dimensions; vector dimension=" + fieldInfo.GetVectorDimension());
            }

            FieldWriter quantizedWriter = new FieldWriter(confidenceInterval, bits, compress, fieldInfo, segmentWriteState.infoStream, (FlatFieldVectorsWriter<float[]>)(rawVectorDelegate));
            fields.Add(quantizedWriter);
            return quantizedWriter;
        }

        return rawVectorDelegate;
    }

    public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        rawVectorDelegate.MergeOneField(fieldInfo, mergeState);
        // Since we know we will not be searching for additional indexing, we can just write the
        // the vectors directly to the new segment.
        // No need to use temporary file as we don't have to re-open for reading
        if (fieldInfo.GetVectorEncoding().Equals(VectorEncoding.FLOAT32))
        {
            ScalarQuantizer mergedQuantizationState = MergeAndRecalculateQuantiles(mergeState, fieldInfo, confidenceInterval, bits);
            MergedQuantizedVectorValues byteVectorValues = MergedQuantizedVectorValues.MergeQuantizedByteVectorValues(fieldInfo, mergeState, mergedQuantizationState);
            long vectorDataOffset = quantizedVectorData.AlignFilePointer(sizeof(float));
            DocsWithFieldSet docsWithField = WriteQuantizedVectorData(quantizedVectorData, byteVectorValues, bits, compress);
            long vectorDataLength = quantizedVectorData.GetFilePointer() - vectorDataOffset;
            WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, confidenceInterval, bits, compress, mergedQuantizationState.GetLowerQuantile(), mergedQuantizationState.GetUpperQuantile(), docsWithField);
        }
    }

    public override CloseableRandomVectorScorerSupplier MergeOneFieldToIndex(FieldInfo fieldInfo, MergeState mergeState)
    {
        if (fieldInfo.GetVectorEncoding().Equals(VectorEncoding.FLOAT32))
        {
            // Simply merge the underlying delegate, which just copies the raw vector data to a new
            // segment file
            rawVectorDelegate.MergeOneField(fieldInfo, mergeState);
            ScalarQuantizer mergedQuantizationState = MergeAndRecalculateQuantiles(mergeState, fieldInfo, confidenceInterval, bits);
            return MergeOneFieldToIndex(segmentWriteState, fieldInfo, mergeState, mergedQuantizationState);
        }

        // We only merge the delegate, since the field type isn't float32, quantization wasn't
        // supported, so bypass it.
        return rawVectorDelegate.MergeOneFieldToIndex(fieldInfo, mergeState);
    }

    public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        rawVectorDelegate.Flush(maxDoc, sortMap);
        foreach (FieldWriter field in fields)
        {
            ScalarQuantizer quantizer = field.CreateQuantizer();
            if (sortMap == null)
            {
                WriteField(field, maxDoc, quantizer);
            }
            else
            {
                WriteSortingField(field, maxDoc, sortMap, quantizer);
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
        rawVectorDelegate.Finish();
        if (meta != null)
        {
            // write end of fields marker
            meta.WriteInt(-1);
            CodecUtil.WriteFooter(meta);
        }

        if (quantizedVectorData != null)
        {
            CodecUtil.WriteFooter(quantizedVectorData);
        }
    }

    public override long RamBytesUsed()
    {
        long total = SHALLOW_RAM_BYTES_USED;
        foreach (FieldWriter field in fields)
        {
            // the field tracks the delegate field usage
            total += field.RamBytesUsed();
        }

        return total;
    }

    private void WriteField(FieldWriter fieldData, int maxDoc, ScalarQuantizer scalarQuantizer)
    {
        // write vector values
        long vectorDataOffset = quantizedVectorData.AlignFilePointer(sizeof(float));
        WriteQuantizedVectors(fieldData, scalarQuantizer);
        long vectorDataLength = quantizedVectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, confidenceInterval, bits, compress, scalarQuantizer.GetLowerQuantile(), scalarQuantizer.GetUpperQuantile(), fieldData.GetDocsWithFieldSet());
    }

    private void WriteMeta(FieldInfo field, int maxDoc, long vectorDataOffset, long vectorDataLength, float confidenceInterval, byte bits, bool compress, float lowerQuantile, float upperQuantile, DocsWithFieldSet docsWithField)
    {
        meta.WriteInt(field.number);
        meta.WriteInt(field.GetVectorEncoding().Ordinal());
        meta.WriteInt(field.GetVectorSimilarityFunction().Ordinal());
        meta.WriteVLong(vectorDataOffset);
        meta.WriteVLong(vectorDataLength);
        meta.WriteVInt(field.GetVectorDimension());
        int count = docsWithField.Cardinality();
        meta.WriteInt(count);
        if (count > 0)
        {
            if (!(Float.IsFinite(lowerQuantile) && Float.IsFinite(upperQuantile)))
                Debug.Fail("Float.IsFinite(lowerQuantile)&&Float.IsFinite(upperQuantile)");
            if (version >= Lucene99ScalarQuantizedVectorsFormat.VERSION_ADD_BITS)
            {
                meta.WriteInt(confidenceInterval == null ? -1 : Float.FloatToIntBits(confidenceInterval));
                meta.WriteByte(bits);
                meta.WriteByte(compress ? (byte)(1) : (byte)(0));
            }
            else
            {
                if (!(confidenceInterval == null || confidenceInterval != DYNAMIC_CONFIDENCE_INTERVAL))
                    Debug.Fail("confidenceInterval==null||confidenceInterval!=DYNAMIC_CONFIDENCE_INTERVAL");
                meta.WriteInt(Float.FloatToIntBits(confidenceInterval == null ? CalculateDefaultConfidenceInterval(field.GetVectorDimension()) : confidenceInterval));
            }

            meta.WriteInt(Float.FloatToIntBits(lowerQuantile));
            meta.WriteInt(Float.FloatToIntBits(upperQuantile));
        }

        // write docIDs
        OrdToDocDISIReaderConfiguration.WriteStoredMeta(DIRECT_MONOTONIC_BLOCK_SHIFT, meta, quantizedVectorData, count, maxDoc, docsWithField);
    }

    private void WriteQuantizedVectors(FieldWriter fieldData, ScalarQuantizer scalarQuantizer)
    {
        byte[] vector = new byte[fieldData.fieldInfo.GetVectorDimension()];
        byte[] compressedVector = fieldData.compress ? OffHeapQuantizedByteVectorValues.CompressedArray(fieldData.fieldInfo.GetVectorDimension(), bits) : null;
        ByteBuffer offsetBuffer = ByteBuffer.Allocate(sizeof(float)).Order(ByteOrder.LITTLE_ENDIAN);
        float[] copy = fieldData.normalize ? new float[fieldData.fieldInfo.GetVectorDimension()] : null;
        if (!(fieldData.GetVectors().IsEmpty() || scalarQuantizer != null))
            Debug.Fail("fieldData.GetVectors().IsEmpty()||scalarQuantizer!=null");
        foreach (float[] v in fieldData.GetVectors())
        {
            if (fieldData.normalize)
            {
                Array.Copy(v, 0, copy, 0, copy.Length);
                VectorUtil.L2normalize(copy);
                v = copy;
            }

            float offsetCorrection = scalarQuantizer.Quantize(v, vector, fieldData.fieldInfo.GetVectorSimilarityFunction());
            if (compressedVector != null)
            {
                OffHeapQuantizedByteVectorValues.CompressBytes(vector, compressedVector);
                quantizedVectorData.WriteBytes(compressedVector, compressedVector.Length);
            }
            else
            {
                quantizedVectorData.WriteBytes(vector, vector.Length);
            }

            offsetBuffer.PutFloat(offsetCorrection);
            quantizedVectorData.WriteBytes(offsetBuffer.Array(), offsetBuffer.Array().length);
            offsetBuffer.Rewind();
        }
    }

    private void WriteSortingField(FieldWriter fieldData, int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, ScalarQuantizer scalarQuantizer)
    {
        int[] ordMap = new int[fieldData.GetDocsWithFieldSet().Cardinality()]; // new ord to old ord
        DocsWithFieldSet newDocsWithField = new DocsWithFieldSet();
        MapOldOrdToNewOrd(fieldData.GetDocsWithFieldSet(), sortMap, null, ordMap, newDocsWithField);
        // write vector values
        long vectorDataOffset = quantizedVectorData.AlignFilePointer(sizeof(float));
        WriteSortedQuantizedVectors(fieldData, ordMap, scalarQuantizer);
        long quantizedVectorLength = quantizedVectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, quantizedVectorLength, confidenceInterval, bits, compress, scalarQuantizer.GetLowerQuantile(), scalarQuantizer.GetUpperQuantile(), newDocsWithField);
    }

    private void WriteSortedQuantizedVectors(FieldWriter fieldData, int[] ordMap, ScalarQuantizer scalarQuantizer)
    {
        byte[] vector = new byte[fieldData.fieldInfo.GetVectorDimension()];
        byte[] compressedVector = fieldData.compress ? OffHeapQuantizedByteVectorValues.CompressedArray(fieldData.fieldInfo.GetVectorDimension(), bits) : null;
        ByteBuffer offsetBuffer = ByteBuffer.Allocate(sizeof(float)).Order(ByteOrder.LITTLE_ENDIAN);
        float[] copy = fieldData.normalize ? new float[fieldData.fieldInfo.GetVectorDimension()] : null;
        foreach (int ordinal in ordMap)
        {
            float[] v = fieldData.GetVectors()[ordinal];
            if (fieldData.normalize)
            {
                Array.Copy(v, 0, copy, 0, copy.Length);
                VectorUtil.L2normalize(copy);
                v = copy;
            }

            float offsetCorrection = scalarQuantizer.Quantize(v, vector, fieldData.fieldInfo.GetVectorSimilarityFunction());
            if (compressedVector != null)
            {
                OffHeapQuantizedByteVectorValues.CompressBytes(vector, compressedVector);
                quantizedVectorData.WriteBytes(compressedVector, compressedVector.Length);
            }
            else
            {
                quantizedVectorData.WriteBytes(vector, vector.Length);
            }

            offsetBuffer.PutFloat(offsetCorrection);
            quantizedVectorData.WriteBytes(offsetBuffer.Array(), offsetBuffer.Array().length);
            offsetBuffer.Rewind();
        }
    }

    private ScalarQuantizedCloseableRandomVectorScorerSupplier MergeOneFieldToIndex(SegmentWriteState segmentWriteState, FieldInfo fieldInfo, MergeState mergeState, ScalarQuantizer mergedQuantizationState)
    {
        if (segmentWriteState.infoStream.IsEnabled(QUANTIZED_VECTOR_COMPONENT))
        {
            segmentWriteState.infoStream.Message(QUANTIZED_VECTOR_COMPONENT, "quantized field=" + " confidenceInterval=" + confidenceInterval + " minQuantile=" + mergedQuantizationState.GetLowerQuantile() + " maxQuantile=" + mergedQuantizationState.GetUpperQuantile());
        }

        long vectorDataOffset = quantizedVectorData.AlignFilePointer(sizeof(float));
        Org.Apache.Lucene.Store.IndexOutput tempQuantizedVectorData = segmentWriteState.directory.CreateTempOutput(quantizedVectorData.GetName(), "temp", segmentWriteState.context);
        IndexInput quantizationDataInput = null;
        bool success = false;
        try
        {
            MergedQuantizedVectorValues byteVectorValues = MergedQuantizedVectorValues.MergeQuantizedByteVectorValues(fieldInfo, mergeState, mergedQuantizationState);
            DocsWithFieldSet docsWithField = WriteQuantizedVectorData(tempQuantizedVectorData, byteVectorValues, bits, compress);
            CodecUtil.WriteFooter(tempQuantizedVectorData);
            IOUtils.Dispose(tempQuantizedVectorData);
            quantizationDataInput = segmentWriteState.directory.OpenInput(tempQuantizedVectorData.GetName(), segmentWriteState.context);
            quantizedVectorData.CopyBytes(quantizationDataInput, quantizationDataInput.Length() - CodecUtil.FooterLength());
            long vectorDataLength = quantizedVectorData.GetFilePointer() - vectorDataOffset;
            CodecUtil.RetrieveChecksum(quantizationDataInput);
            WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, confidenceInterval, bits, compress, mergedQuantizationState.GetLowerQuantile(), mergedQuantizationState.GetUpperQuantile(), docsWithField);
            success = true;
            IndexInput finalQuantizationDataInput = quantizationDataInput;
            return new ScalarQuantizedCloseableRandomVectorScorerSupplier((() =>
            {
                IOUtils.Dispose(finalQuantizationDataInput);
                segmentWriteState.directory.DeleteFile(tempQuantizedVectorData.GetName());
            }), docsWithField.Cardinality(), vectorsScorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), new OffHeapQuantizedByteVectorValues.DenseOffHeapVectorValues(fieldInfo.GetVectorDimension(), docsWithField.Cardinality(), mergedQuantizationState, compress, fieldInfo.GetVectorSimilarityFunction(), vectorsScorer, quantizationDataInput)));
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(tempQuantizedVectorData, quantizationDataInput);
                IOUtils.DeleteFilesIgnoringExceptions(segmentWriteState.directory, tempQuantizedVectorData.GetName());
            }
        }
    }

    internal static ScalarQuantizer MergeQuantiles(IList<ScalarQuantizer> quantizationStates, IntArrayList segmentSizes, byte bits)
    {
        if (!(quantizationStates.Count() == segmentSizes.Count()))
            Debug.Fail("quantizationStates.Count==segmentSizes.Count");
        if (quantizationStates.IsEmpty())
        {
            return null;
        }

        float lowerQuantile = 0F;
        float upperQuantile = 0F;
        int totalCount = 0;
        for (int i = 0; i < quantizationStates.Count; i++)
        {
            if (quantizationStates[i] == null)
            {
                return null;
            }

            lowerQuantile += quantizationStates[i].GetLowerQuantile() * segmentSizes[i];
            upperQuantile += quantizationStates[i].GetUpperQuantile() * segmentSizes[i];
            totalCount += segmentSizes[i];
            if (quantizationStates[i].GetBits() != bits)
            {
                return null;
            }
        }

        lowerQuantile /= totalCount;
        upperQuantile /= totalCount;
        return new ScalarQuantizer(lowerQuantile, upperQuantile, bits);
    }

    /// <summary>
    /// Returns true if the quantiles of the merged state are too far from the quantiles of the
    /// individual states.
    /// </summary>
    /// <param name = "mergedQuantizationState">The merged quantization state</param>
    /// <param name = "quantizationStates">The quantization states of the individual segments</param>
    /// <returns>true if the quantiles should be recomputed</returns>
    internal static bool ShouldRecomputeQuantiles(ScalarQuantizer mergedQuantizationState, IList<ScalarQuantizer> quantizationStates)
    {
        // calculate the limit for the quantiles to be considered too far apart
        // We utilize upper & lower here to determine if the new upper and merged upper would
        // drastically
        // change the quantization buckets for floats
        // This is a fairly conservative check.
        float limit = (mergedQuantizationState.GetUpperQuantile() - mergedQuantizationState.GetLowerQuantile()) / QUANTILE_RECOMPUTE_LIMIT;
        foreach (ScalarQuantizer quantizationState in quantizationStates)
        {
            if (Math.Abs(quantizationState.GetUpperQuantile() - mergedQuantizationState.GetUpperQuantile()) > limit)
            {
                return true;
            }

            if (Math.Abs(quantizationState.GetLowerQuantile() - mergedQuantizationState.GetLowerQuantile()) > limit)
            {
                return true;
            }
        }

        return false;
    }

    private static QuantizedVectorsReader GetQuantizedKnnVectorsReader(KnnVectorsReader vectorsReader, string fieldName)
    {
        if (vectorsReader is PerFieldKnnVectorsFormat.FieldsReader candidateReader)
        {
            vectorsReader = candidateReader.GetFieldReader(fieldName);
        }

        if (vectorsReader is QuantizedVectorsReader reader)
        {
            return reader;
        }

        return null;
    }

    private static ScalarQuantizer GetQuantizedState(KnnVectorsReader vectorsReader, string fieldName)
    {
        QuantizedVectorsReader reader = GetQuantizedKnnVectorsReader(vectorsReader, fieldName);
        if (reader != null)
        {
            return reader.GetQuantizationState(fieldName);
        }

        return null;
    }

    /// <summary>
    /// Merges the quantiles of the segments and recalculates the quantiles if necessary.
    /// </summary>
    /// <param name = "mergeState">The merge state</param>
    /// <param name = "fieldInfo">The field info</param>
    /// <param name = "confidenceInterval">The confidence interval</param>
    /// <param name = "bits">The number of bits</param>
    /// <returns>The merged quantiles</returns>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public static ScalarQuantizer MergeAndRecalculateQuantiles(MergeState mergeState, FieldInfo fieldInfo, float confidenceInterval, byte bits)
    {
        if (!(fieldInfo.GetVectorEncoding().Equals(VectorEncoding.FLOAT32)))
            Debug.Fail("fieldInfo.GetVectorEncoding().Equals(VectorEncoding.FLOAT32)");
        IList<ScalarQuantizer> quantizationStates = new List(mergeState.liveDocs.Length);
        IntArrayList segmentSizes = new IntArrayList(mergeState.liveDocs.Length);
        for (int i = 0; i < mergeState.liveDocs.Length; i++)
        {
            FloatVectorValues fvv;
            if (HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name) && (fvv = mergeState.knnVectorsReaders[i].GetFloatVectorValues(fieldInfo.name)) != null && fvv.Count() > 0)
            {
                ScalarQuantizer quantizationState = GetQuantizedState(mergeState.knnVectorsReaders[i], fieldInfo.name);
                // If we have quantization state, we can utilize that to make merging cheaper
                quantizationStates.Add(quantizationState);
                segmentSizes.Add(fvv.Count);
            }
        }

        ScalarQuantizer mergedQuantiles = MergeQuantiles(quantizationStates, segmentSizes, bits);
        // Segments no providing quantization state indicates that their quantiles were never
        // calculated.
        // To be safe, we should always recalculate given a sample set over all the float vectors in the
        // merged
        // segment view
        if (mergedQuantiles == null || bits <= 4 || ShouldRecomputeQuantiles(mergedQuantiles, quantizationStates))
        {
            int numVectors = 0;
            DocIdSetIterator iter = KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState).GetEnumerator();
            // iterate vectorValues and increment numVectors
            for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
            {
                numVectors++;
            }

            return BuildScalarQuantizer(KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState), numVectors, fieldInfo.GetVectorSimilarityFunction(), confidenceInterval, bits);
        }

        return mergedQuantiles;
    }

    internal static ScalarQuantizer BuildScalarQuantizer(FloatVectorValues floatVectorValues, int numVectors, VectorSimilarityFunction vectorSimilarityFunction, float confidenceInterval, byte bits)
    {
        if (vectorSimilarityFunction == VectorSimilarityFunction.COSINE)
        {
            floatVectorValues = new NormalizedFloatVectorValues(floatVectorValues);
            vectorSimilarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        }

        if (confidenceInterval != null && confidenceInterval == DYNAMIC_CONFIDENCE_INTERVAL)
        {
            return ScalarQuantizer.FromVectorsAutoInterval(floatVectorValues, vectorSimilarityFunction, numVectors, bits);
        }

        return ScalarQuantizer.FromVectors(floatVectorValues, confidenceInterval == null ? CalculateDefaultConfidenceInterval(floatVectorValues.Dimension()) : confidenceInterval, numVectors, bits);
    }

    /// <summary>
    /// Returns true if the quantiles of the new quantization state are too far from the quantiles of
    /// the existing quantization state. This would imply that floating point values would slightly
    /// shift quantization buckets.
    /// </summary>
    /// <param name = "existingQuantiles">The existing quantiles for a segment</param>
    /// <param name = "newQuantiles">The new quantiles for a segment, could be merged, or fully re-calculated</param>
    /// <returns>true if the floating point values should be requantized</returns>
    internal static bool ShouldRequantize(ScalarQuantizer existingQuantiles, ScalarQuantizer newQuantiles)
    {
        float tol = REQUANTIZATION_LIMIT * (newQuantiles.GetUpperQuantile() - newQuantiles.GetLowerQuantile()) / 128F;
        if (Math.Abs(existingQuantiles.GetUpperQuantile() - newQuantiles.GetUpperQuantile()) > tol)
        {
            return true;
        }

        return Math.Abs(existingQuantiles.GetLowerQuantile() - newQuantiles.GetLowerQuantile()) > tol;
    }

    /// <summary>
    /// Writes the vector values to the output and returns a set of documents that contains vectors.
    /// </summary>
    public static DocsWithFieldSet WriteQuantizedVectorData(Org.Apache.Lucene.Store.IndexOutput output, QuantizedByteVectorValues quantizedByteVectorValues, byte bits, bool compress)
    {
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        byte[] compressedVector = compress ? OffHeapQuantizedByteVectorValues.CompressedArray(quantizedByteVectorValues.Dimension(), bits) : null;
        KnnVectorValues.DocIndexIterator iter = quantizedByteVectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            // write vector
            byte[] binaryValue = quantizedByteVectorValues.VectorValue(iter.Index());
            if (!(binaryValue.Length == quantizedByteVectorValues.Dimension()))
                Debug.Fail("dim=" + quantizedByteVectorValues.Dimension() + " len=" + binaryValue.Length);
            if (compressedVector != null)
            {
                OffHeapQuantizedByteVectorValues.CompressBytes(binaryValue, compressedVector);
                output.WriteBytes(compressedVector, compressedVector.Length);
            }
            else
            {
                output.WriteBytes(binaryValue, binaryValue.Length);
            }

            output.WriteInt(Float.FloatToIntBits(quantizedByteVectorValues.GetScoreCorrectionConstant(iter.Index())));
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, quantizedVectorData, rawVectorDelegate);
    }

    internal class FieldWriter : FlatFieldVectorsWriter<float[]>
    {
        private static readonly long SHALLOW_SIZE = ShallowSizeOfInstance(typeof(FieldWriter));
        private readonly FieldInfo fieldInfo;
        private readonly float confidenceInterval;
        private readonly byte bits;
        private readonly bool compress;
        private readonly InfoStream infoStream;
        private readonly bool normalize;
        private bool finished;
        private readonly FlatFieldVectorsWriter<float[]> flatFieldVectorsWriter;
        internal FieldWriter(float confidenceInterval, byte bits, bool compress, FieldInfo fieldInfo, InfoStream infoStream, FlatFieldVectorsWriter<float[]> indexWriter) : base()
        {
            this.confidenceInterval = confidenceInterval;
            this.bits = bits;
            this.fieldInfo = fieldInfo;
            this.normalize = fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.COSINE;
            this.infoStream = infoStream;
            this.compress = compress;
            this.flatFieldVectorsWriter = Objects.RequireNonNull(indexWriter);
        }

        public override bool IsFinished()
        {
            return finished && flatFieldVectorsWriter.IsFinished();
        }

        public override void Finish()
        {
            if (finished)
            {
                return;
            }

            if (!(flatFieldVectorsWriter.IsFinished()))
                Debug.Fail("flatFieldVectorsWriter.IsFinished()");
            finished = true;
        }

        internal virtual ScalarQuantizer CreateQuantizer()
        {
            if (!(flatFieldVectorsWriter.IsFinished()))
                Debug.Fail("flatFieldVectorsWriter.IsFinished()");
            IList<float[]> floatVectors = flatFieldVectorsWriter.GetVectors();
            if (floatVectors.Count == 0)
            {
                return new ScalarQuantizer(0, 0, bits);
            }

            ScalarQuantizer quantizer = BuildScalarQuantizer(new FloatVectorWrapper(floatVectors), floatVectors.Count, fieldInfo.GetVectorSimilarityFunction(), confidenceInterval, bits);
            if (infoStream.IsEnabled(QUANTIZED_VECTOR_COMPONENT))
            {
                infoStream.Message(QUANTIZED_VECTOR_COMPONENT, "quantized field=" + " confidenceInterval=" + confidenceInterval + " bits=" + bits + " minQuantile=" + quantizer.GetLowerQuantile() + " maxQuantile=" + quantizer.GetUpperQuantile());
            }

            return quantizer;
        }

        public override long RamBytesUsed()
        {
            long size = SHALLOW_SIZE;
            size += flatFieldVectorsWriter.RamBytesUsed();
            return size;
        }

        public override void AddValue(int docID, float[] vectorValue)
        {
            flatFieldVectorsWriter.AddValue(docID, vectorValue);
        }

        public override float[] CopyValue(float[] vectorValue)
        {
            throw new NotSupportedException();
        }

        public override IList<float[]> GetVectors()
        {
            return flatFieldVectorsWriter.GetVectors();
        }

        public override DocsWithFieldSet GetDocsWithFieldSet()
        {
            return flatFieldVectorsWriter.GetDocsWithFieldSet();
        }
    }

    internal class FloatVectorWrapper : FloatVectorValues
    {
        private readonly IList<float[]> vectorList;
        internal FloatVectorWrapper(IList<float[]> vectorList)
        {
            this.vectorList = vectorList;
        }

        public override int Dimension()
        {
            return vectorList[0].Length;
        }

        public override int Size()
        {
            return vectorList.Count;
        }

        public override FloatVectorValues Copy()
        {
            return this;
        }

        public override float[] VectorValue(int ord)
        {
            if (ord < 0 || ord >= vectorList.Count)
            {
                throw new System.IO.IOException("vector ord " + ord + " out of bounds");
            }

            return vectorList[ord];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }
    }

    internal class QuantizedByteVectorValueSub : DocIDMerger.Sub
    {
        private readonly QuantizedByteVectorValues values;
        private readonly KnnVectorValues.DocIndexIterator iterator;
        internal QuantizedByteVectorValueSub(MergeState.DocMap docMap, QuantizedByteVectorValues values) : base(docMap)
        {
            this.values = values;
            iterator = values.GetEnumerator();
            if (!(iterator.DocID() == -1))
                Debug.Fail("iterator.DocID()==-1");
        }

        public override int NextDoc()
        {
            return iterator.NextDoc();
        }

        public virtual int Index()
        {
            return iterator.Index();
        }
    }

    /// <summary>
    /// Returns a merged view over all the segment's {@link QuantizedByteVectorValues}.
    /// </summary>
    internal class MergedQuantizedVectorValues : QuantizedByteVectorValues
    {
        public static MergedQuantizedVectorValues MergeQuantizedByteVectorValues(FieldInfo fieldInfo, MergeState mergeState, ScalarQuantizer scalarQuantizer)
        {
            if (!(fieldInfo != null && fieldInfo.HasVectorValues()))
                Debug.Fail("fieldInfo!=null&&fieldInfo.HasVectorValues()");
            IList<QuantizedByteVectorValueSub> subs = new List();
            for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
            {
                if (HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
                {
                    QuantizedVectorsReader reader = GetQuantizedKnnVectorsReader(mergeState.knnVectorsReaders[i], fieldInfo.name);
                    if (!(scalarQuantizer != null))
                        Debug.Fail("scalarQuantizer!=null");
                    QuantizedByteVectorValueSub sub;
                    // Either our quantization parameters are way different than the merged ones
                    // Or we have never been quantized.
                    if (reader == null || reader.GetQuantizationState(fieldInfo.name) == null || scalarQuantizer.GetBits() <= 4 || ShouldRequantize(reader.GetQuantizationState(fieldInfo.name), scalarQuantizer))
                    {
                        FloatVectorValues toQuantize = mergeState.knnVectorsReaders[i].GetFloatVectorValues(fieldInfo.name);
                        if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.COSINE)
                        {
                            toQuantize = new NormalizedFloatVectorValues(toQuantize);
                        }

                        sub = new QuantizedByteVectorValueSub(mergeState.docMaps[i], new QuantizedFloatVectorValues(toQuantize, fieldInfo.GetVectorSimilarityFunction(), scalarQuantizer));
                    }
                    else
                    {
                        sub = new QuantizedByteVectorValueSub(mergeState.docMaps[i], new OffsetCorrectedQuantizedByteVectorValues(reader.GetQuantizedVectorValues(fieldInfo.name), fieldInfo.GetVectorSimilarityFunction(), scalarQuantizer, reader.GetQuantizationState(fieldInfo.name)));
                    }

                    subs.Add(sub);
                }
            }

            return new MergedQuantizedVectorValues(subs, mergeState);
        }

        private readonly IList<QuantizedByteVectorValueSub> subs;
        private readonly DocIDMerger<QuantizedByteVectorValueSub> docIdMerger;
        private readonly int size;
        private QuantizedByteVectorValueSub current;
        private MergedQuantizedVectorValues(IList<QuantizedByteVectorValueSub> subs, MergeState mergeState)
        {
            this.subs = subs;
            docIdMerger = DocIDMerger.Of(subs, mergeState.needsIndexSort);
            int totalSize = 0;
            foreach (QuantizedByteVectorValueSub sub in subs)
            {
                totalSize += sub.values.Count;
            }

            size = totalSize;
        }

        public override byte[] VectorValue(int ord)
        {
            return current.values.VectorValue(current.Index());
        }

        public override DocIndexIterator GetEnumerator()
        {
            return new CompositeIterator();
        }

        public override int Size()
        {
            return size;
        }

        public override int Dimension()
        {
            return subs[0].values.Dimension();
        }

        public override float GetScoreCorrectionConstant(int ord)
        {
            return current.values.GetScoreCorrectionConstant(current.Index());
        }

        private class CompositeIterator : DocIndexIterator
        {
            private int docId;
            private int ord;
            public CompositeIterator()
            {
                docId = -1;
                ord = -1;
            }

            public override int Index()
            {
                return ord;
            }

            public override int DocID()
            {
                return docId;
            }

            public override int NextDoc()
            {
                this.pclass.current = this.pclass.docIdMerger.Next();
                if (this.pclass.current == null)
                {
                    docId = NO_MORE_DOCS;
                    ord = NO_MORE_DOCS;
                }
                else
                {
                    docId = this.pclass.current.mappedDocID;
                    ++ord;
                }

                return docId;
            }

            public override int Advance(int target)
            {
                throw new NotSupportedException();
            }

            public override long Cost()
            {
                return this.pclass.size;
            }

            private readonly MergedQuantizedVectorValues pclass;
        }
    }

    internal class QuantizedFloatVectorValues : QuantizedByteVectorValues
    {
        private readonly FloatVectorValues values;
        private readonly ScalarQuantizer quantizer;
        private readonly byte[] quantizedVector;
        private int lastOrd = -1;
        private float offsetValue = 0F;
        private readonly VectorSimilarityFunction vectorSimilarityFunction;
        public QuantizedFloatVectorValues(FloatVectorValues values, VectorSimilarityFunction vectorSimilarityFunction, ScalarQuantizer quantizer)
        {
            this.values = values;
            this.quantizer = quantizer;
            this.quantizedVector = new byte[values.Dimension()];
            this.vectorSimilarityFunction = vectorSimilarityFunction;
        }

        public override float GetScoreCorrectionConstant(int ord)
        {
            if (ord != lastOrd)
            {
                throw new InvalidOperationException("attempt to retrieve score correction for different ord " + ord + " than the quantization was done for: " + lastOrd);
            }

            return offsetValue;
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Count();
        }

        public override byte[] VectorValue(int ord)
        {
            if (ord != lastOrd)
            {
                offsetValue = Quantize(ord);
                lastOrd = ord;
            }

            return quantizedVector;
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }

        private float Quantize(int ord)
        {
            return quantizer.Quantize(values.VectorValue(ord), quantizedVector, vectorSimilarityFunction);
        }

        public override int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return values.GetEnumerator();
        }
    }

    internal sealed class ScalarQuantizedCloseableRandomVectorScorerSupplier : CloseableRandomVectorScorerSupplier
    {
        private readonly RandomVectorScorerSupplier supplier;
        private readonly IDisposable onClose;
        private readonly int numVectors;
        internal ScalarQuantizedCloseableRandomVectorScorerSupplier(IDisposable onClose, int numVectors, RandomVectorScorerSupplier supplier)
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

    internal sealed class OffsetCorrectedQuantizedByteVectorValues : QuantizedByteVectorValues
    {
        private readonly QuantizedByteVectorValues @in;
        private readonly VectorSimilarityFunction vectorSimilarityFunction;
        private readonly ScalarQuantizer scalarQuantizer, oldScalarQuantizer;
        internal OffsetCorrectedQuantizedByteVectorValues(QuantizedByteVectorValues @in, VectorSimilarityFunction vectorSimilarityFunction, ScalarQuantizer scalarQuantizer, ScalarQuantizer oldScalarQuantizer)
        {
            this.@in = @in;
            this.vectorSimilarityFunction = vectorSimilarityFunction;
            this.scalarQuantizer = scalarQuantizer;
            this.oldScalarQuantizer = oldScalarQuantizer;
        }

        public override float GetScoreCorrectionConstant(int ord)
        {
            return scalarQuantizer.RecalculateCorrectiveOffset(@in.VectorValue(ord), oldScalarQuantizer, vectorSimilarityFunction);
        }

        public override int Dimension()
        {
            return @in.Dimension();
        }

        public override int Size()
        {
            return @in.Count();
        }

        public override byte[] VectorValue(int ord)
        {
            return @in.VectorValue(ord);
        }

        public override int OrdToDoc(int ord)
        {
            return @in.OrdToDoc(ord);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return @in.GetEnumerator();
        }
    }

    internal sealed class NormalizedFloatVectorValues : FloatVectorValues
    {
        private readonly FloatVectorValues values;
        private readonly float[] normalizedVector;
        public NormalizedFloatVectorValues(FloatVectorValues values)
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
            return values.Count();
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
