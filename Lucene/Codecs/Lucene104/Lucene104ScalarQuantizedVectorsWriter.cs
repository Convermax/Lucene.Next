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
using Lucene.Util.Hnsw;
using Lucene.Document.Column;
using static Lucene.Codecs.KnnVectorsWriter.MergedVectorValues;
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
    private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
    private bool finished;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene104ScalarQuantizedVectorsWriter(SegmentWriteState state, ScalarEncoding encoding, FlatVectorsWriter rawVectorDelegate, Lucene104ScalarQuantizedVectorScorer vectorsScorer) : base(vectorsScorer)
    {
        this.vectorScorer = vectorsScorer;
        this.encoding = encoding;
        this.segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.META_EXTENSION);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.VECTOR_DATA_EXTENSION);
        this.rawVectorDelegate = rawVectorDelegate;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS));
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
            PackIndexRecord(encoding, scratch, vector);

            vectorData.WriteBytes(vector, vector.Length);
            WriteCorrections(vectorData, corrections);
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
            PackIndexRecord(encoding, scratch, vector);

            vectorData.WriteBytes(vector, vector.Length);
            WriteCorrections(vectorData, corrections);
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

    /// <summary>
    /// The merged float vectors of the field, as the quantizer sees them: inflated from fp16 if need
    /// be, and normalized for COSINE.
    /// </summary>
    private FloatVectorValues MergedFloatVectorValues(FieldInfo fieldInfo, MergeState mergeState)
    {
        FloatVectorValues vectorValues = fieldInfo.GetVectorEncoding() == VectorEncoding.FLOAT16 ? new Float16AsFloatVectorValues(MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState)) : MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
        if (fieldInfo.GetVectorSimilarityFunction() == COSINE)
        {
            vectorValues = new NormalizedFloatVectorValues(vectorValues);
        }

        return vectorValues;
    }

    private QuantizedByteVectorValues MergedQuantizedVectorValues(FieldInfo fieldInfo, MergeState mergeState, float[] centroid)
    {
        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction());

        return new QuantizedFloatVectorValues(MergedFloatVectorValues(fieldInfo, mergeState), quantizer, encoding, centroid);
    }

    public override void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState, _ => false);
    }

    /// <summary>
    /// {@inheritDoc}
    ///
    /// <p>HNSW merges call this overload rather than {@link #mergeOneFlatVectorField(FieldInfo,
    /// MergeState)}, so subclasses that customize merging must override this method too.
    /// </summary>
    public override MergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        return MergeOneFlatVectorField(fieldInfo, mergeState, needsMergeScorer);
    }

    private MergeScorerData MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        // Don't need access to the random vectors, we can just use the merged
        rawVectorDelegate.MergeOneFlatVectorField(fieldInfo, mergeState);
        if (fieldInfo.GetVectorEncoding().IsFloatingPoint() == false)
        {
            return null;
        }

        float[] mergedCentroid = new float[fieldInfo.GetVectorDimension()];
        int vectorCount = MergeAndRecalculateCentroids(mergeState, fieldInfo, mergedCentroid);
        if (segmentWriteState.infoStream.IsEnabled(QUANTIZED_VECTOR_COMPONENT))
        {
            segmentWriteState.infoStream.Message(QUANTIZED_VECTOR_COMPONENT, "Vectors' count:" + vectorCount);
        }

        // Only asymmetric encodings have query-side records, and both FLOAT16 and FLOAT32 fields
        // score graphs with them.
        bool prepareQueryData = encoding.IsAsymmetric() && fieldInfo.GetVectorEncoding().IsFloatingPoint() && needsMergeScorer(vectorCount);
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        DocsWithFieldSet docsWithField;
        MergeScorerData mergeScorerData = null;
        if (prepareQueryData)
        {
            docsWithField = new DocsWithFieldSet();
            mergeScorerData = WriteVectorAndQueryData(fieldInfo, mergeState, mergedCentroid, docsWithField);
        }
        else
        {
            QuantizedByteVectorValues quantizedVectorValues = MergedQuantizedVectorValues(fieldInfo, mergeState, mergedCentroid);
            docsWithField = WriteVectorData(vectorData, quantizedVectorValues);
        }

        try
        {
            long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
            float centroidDp = docsWithField.Cardinality() > 0 ? VectorUtil.DotProduct(mergedCentroid, mergedCentroid) : 0;
            WriteMeta(fieldInfo, segmentWriteState.segmentInfo.MaxDoc(), vectorDataOffset, vectorDataLength, mergedCentroid, centroidDp, docsWithField);
            return mergeScorerData;
        }
        catch (Exception t)
        {
            // The handle was never returned, so nobody else can release its records.
            IOUtils.CloseWhileSuppressingExceptions(t, mergeScorerData);
            throw;
        }
    }

    /// <summary>
    /// The quantized query vectors staged for the merge scorer. A graph build reads them by ordinal as
    /// it walks, so they are read at random.
    /// </summary>
    private IOContext QueryDataContext()
    {
        return segmentWriteState.context.WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.RANDOM);
    }

    /// <summary>
    /// Writes merged index-side and query-side records in one pass. Index-side records go to the
    /// quantized vector data file, while query-side records go to a temporary file owned by the
    /// returned handle.
    ///
    /// <p>{@link OptimizedScalarQuantizer#multiScalarQuantize} centers each vector once and quantizes
    /// it at both bit widths.
    /// </summary>
    /// <param name = "docsWithField">filled with the documents that were written</param>
    private MergeScorerData WriteVectorAndQueryData(FieldInfo fieldInfo, MergeState mergeState, float[] centroid, DocsWithFieldSet docsWithField)
    {
        if (!(encoding.IsAsymmetric()))
            throw new InvalidOperationException("encoding.IsAsymmetric()");
        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction());
        FloatVectorValues vectorValues = MergedFloatVectorValues(fieldInfo, mergeState);
        int discretizedDims = encoding.GetDiscreteDimensions(vectorValues.Dimension());
        byte[] indexQuantized = new byte[discretizedDims];
        byte[] queryQuantized = new byte[discretizedDims];
        byte[] indexPacked = encoding switch
        {
            UNSIGNED_BYTE or SEVEN_BIT => indexQuantized,
            PACKED_NIBBLE or SINGLE_BIT_QUERY_NIBBLE or DIBIT_QUERY_NIBBLE => new byte[encoding.GetDocPackedLength(discretizedDims)]
        };
        byte[] queryPacked = new byte[encoding.GetQueryPackedLength(discretizedDims)];
        byte[] bits = new byte[] { encoding.GetBits(), encoding.GetQueryBits() };
        byte[][] destinations = new byte[][] { indexQuantized, queryQuantized };
        string queryDataName = null;
        try
        {
            using (Lucene.Store.IndexOutput queryData = segmentWriteState.directory.CreateTempOutput(segmentWriteState.segmentInfo.name, "queries", QueryDataContext()))
            {
                queryDataName = queryData.GetName();
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                for (int docV = iterator.NextDoc(); docV != NO_MORE_DOCS; docV = iterator.NextDoc())
                {
                    OptimizedScalarQuantizer.QuantizationResult[] corrections = quantizer.MultiScalarQuantize(vectorValues.VectorValue(iterator.Index()), destinations, bits, centroid);
                    // the index side, packed as QuantizedFloatVectorValues packs it
                    PackIndexRecord(encoding, indexQuantized, indexPacked);
                    vectorData.WriteBytes(indexPacked, indexPacked.Length);
                    WriteCorrections(vectorData, corrections[0]);
                    WriteQueryRecord(queryData, queryQuantized, queryPacked, corrections[1]);
                    docsWithField.Add(docV);
                }

                CodecUtil.WriteFooter(queryData);
            }
        }
        catch (Exception t)
        {
            if (queryDataName != null)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, segmentWriteState.directory, queryDataName);
            }

            throw;
        }

        return new PreparedQueryData(segmentWriteState.directory, QueryDataContext(), fieldInfo, vectorScorer, queryDataName);
    }

    /// <summary>
    /// Owns one field's temporary query-side records until its graph scorer takes them over.
    /// </summary>
    private sealed class PreparedQueryData : MergeScorerData
    {
        private readonly Lucene.Store.Directory directory;
        private readonly IOContext context;
        private readonly FieldInfo fieldInfo;
        private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
        private readonly string fileName;
        private bool spent;

        internal PreparedQueryData(Lucene.Store.Directory directory, IOContext context, FieldInfo fieldInfo, Lucene104ScalarQuantizedVectorScorer vectorScorer, string fileName)
        {
            this.directory = directory;
            this.context = context;
            this.fieldInfo = fieldInfo;
            this.vectorScorer = vectorScorer;
            this.fileName = fileName;
        }

        public CloseableRandomVectorScorerSupplier ScorerSupplier(FlatVectorsReader mergedReader)
        {
            if (spent)
            {
                throw new InvalidOperationException("already consumed or closed: " + fileName);
            }

            spent = true;
            bool handedOver = false;
            try
            {
                QuantizedByteVectorValues indexVectors = mergedReader.UnwrapReaderForField(fieldInfo.name) is Lucene104ScalarQuantizedVectorsReader quantizedReader ? quantizedReader.GetQuantizedVectorValues(fieldInfo.name) : null;
                if (indexVectors == null)
                {
                    // not this format's reader, even after unwrapping
                    return null;
                }

                handedOver = true;
                return Lucene104ScalarQuantizedVectorsReader.MergeScorerSupplier(fieldInfo, indexVectors, vectorScorer, directory, context, fileName);
            }
            finally
            {
                if (handedOver == false)
                {
                    IOUtils.DeleteFilesIgnoringExceptions(directory, fileName);
                }
            }
        }

        public void Dispose()
        {
            if (spent == false)
            {
                spent = true;
                IOUtils.DeleteFilesIgnoringExceptions(directory, fileName);
            }
        }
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
            WriteCorrections(output, quantizedByteVectorValues.GetCorrectiveTerms(iterator.Index()));
            docsWithField.Add(docV);
        }

        return docsWithField;
    }

    /// <summary>
    /// Packs a quantized index-side record from {@code scratch} into {@code dest}. {@link
    /// ScalarEncoding#UNSIGNED_BYTE} and {@link ScalarEncoding#SEVEN_BIT} write the quantized bytes as
    /// they are, so for them this is a copy, and callers that pass the same array for both save it.
    /// </summary>
    private static void PackIndexRecord(ScalarEncoding encoding, byte[] scratch, byte[] dest)
    {
        switch (encoding)
        {
            case PACKED_NIBBLE:
                OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, dest);
                break;
            case SINGLE_BIT_QUERY_NIBBLE:
                OptimizedScalarQuantizer.PackAsBinary(scratch, dest);
                break;
            case DIBIT_QUERY_NIBBLE:
                OptimizedScalarQuantizer.TransposeDibit(scratch, dest);
                break;
            case UNSIGNED_BYTE:
            case SEVEN_BIT:
                {
                    if (dest != scratch)
                    {
                        Array.Copy(scratch, 0, dest, 0, scratch.Length);
                    }
                }

                break;
        }

    }

    public override void Dispose()
    {
        // Query-side records are deliberately not released here: this writer is closed before the
        // caller can open the reader a merge scorer needs, so every handle it handed out is pending.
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
            if (knnVectorsReader == null || !HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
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
            if (knnVectorsReader == null || !HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
            {
                continue;
            }

            count += AccumulateCentroid(knnVectorsReader, fieldInfo, mergeState.liveDocs[i], centroid);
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

    private static int AccumulateCentroid(KnnVectorsReader reader, FieldInfo fieldInfo, Bits liveDocs, float[] centroid)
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
            if (liveDocs != null && liveDocs.Get(doc) == false)
            {
                continue;
            }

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

        public override void AddValue(int docID, T vectorValue)
        {
            flatFieldVectorsWriter.AddValue(docID, vectorValue);
            Accumulate(vectorValue);
        }

        /// <summary>
        /// Adds the batch to the flat writer, then accumulates the new vectors. The flat writer records
        /// nothing if the cursor throws, so neither does this writer.
        /// </summary>
        public override void AddDenseValues(int firstDocID, VectorValuesCursor<T> values)
        {
            int firstOrd = GetVectors().Count;
            flatFieldVectorsWriter.AddDenseValues(firstDocID, values);
            IList<T> vectors = GetVectors();
            for (int ord = firstOrd; ord < vectors.Count; ord++)
            {
                Accumulate(vectors[ord]);
            }
        }

        /// <summary>
        /// Adds a stored vector to the centroid sums and caches its magnitude when COSINE.
        /// </summary>
        internal abstract void Accumulate(T vector);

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
        protected void AccumulateFloats(float[] vector)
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

        internal override void Accumulate(float[] vector)
        {
            AccumulateFloats(vector);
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

        internal override void Accumulate(short[] vector)
        {
            Inflate(vector);
            AccumulateFloats(inflated);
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
            PackIndexRecord(encoding, quantized, packed);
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

}
