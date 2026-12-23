using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
public class Lucene104ScalarQuantizedVectorsReader : FlatVectorsReader, QuantizedVectorsReader
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene104ScalarQuantizedVectorsReader));
    private readonly Dictionary<string, FieldEntry> fields;
    private readonly IndexInput quantizedVectorData;
    private readonly FlatVectorsReader rawVectorsReader;
    private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
    public static readonly int EXHAUSTIVE_BULK_SCORE_ORDS = 64;
    public Lucene104ScalarQuantizedVectorsReader(SegmentReadState state, FlatVectorsReader rawVectorsReader, Lucene104ScalarQuantizedVectorScorer vectorsScorer)
    {
        this.fields = new Dictionary<string, FieldEntry>();
        this.vectorScorer = vectorsScorer;
        this.rawVectorsReader = rawVectorsReader;
        int versionMeta = -1;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.META_EXTENSION);
        try
        {
            using (Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
            {
                Exception priorE = null;
                try
                {
                    versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene104ScalarQuantizedVectorsFormat.META_CODEC_NAME, Lucene104ScalarQuantizedVectorsFormat.VERSION_START, Lucene104ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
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

                quantizedVectorData = OpenDataInput(state, versionMeta, VECTOR_DATA_EXTENSION, Lucene104ScalarQuantizedVectorsFormat.VECTOR_DATA_CODEC_NAME, /* how these are read is up to whoever wraps this format */ state.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS));
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    /// <summary>
    /// Copy constructor for {@link #getMergeInstance()}: the copy shares {@code reader}'s open state
    /// and reads raw vectors through {@code rawVectorsReader}, normally the original raw reader's
    /// merge instance. It is used only by the merging thread and is never closed: {@link
    /// #finishMerge()} releases the raw merge instance.
    /// </summary>
    protected Lucene104ScalarQuantizedVectorsReader(Lucene104ScalarQuantizedVectorsReader reader, FlatVectorsReader rawVectorsReader)
    {
        this.fields = reader.fields;
        this.quantizedVectorData = reader.quantizedVectorData;
        this.rawVectorsReader = rawVectorsReader;
        this.vectorScorer = reader.vectorScorer;
    }

    /// <summary>
    /// Returns a copy of this reader that reads raw vectors through the raw reader's merge instance. A
    /// subclass must override this method and build its own copy through the {@link
    /// #Lucene104ScalarQuantizedVectorsReader(Lucene104ScalarQuantizedVectorsReader,
    /// FlatVectorsReader) copy constructor}, or its merge instance will be a plain {@code
    /// Lucene104ScalarQuantizedVectorsReader}.
    /// </summary>
    public override FlatVectorsReader GetMergeInstance()
    {
        return new Lucene104ScalarQuantizedVectorsReader(this, rawVectorsReader.GetMergeInstance());
    }

    public override void FinishMerge()
    {
        rawVectorsReader.FinishMerge();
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

            FieldEntry fieldEntry = ReadField(meta, info);
            ValidateFieldEntry(info, fieldEntry);
            fields.Put(info.name, fieldEntry);
        }
    }

    internal static void ValidateFieldEntry(FieldInfo info, FieldEntry fieldEntry)
    {
        int dimension = info.GetVectorDimension();
        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + dimension + " != " + fieldEntry.dimension);
        }

        long numQuantizedVectorBytes = checked((fieldEntry.scalarEncoding.GetDocPackedLength(dimension) + (sizeof(float) * 3) + sizeof(int)) * (long)(fieldEntry.size));
        if (numQuantizedVectorBytes != fieldEntry.vectorDataLength)
        {
            throw new InvalidOperationException("vector data length " + fieldEntry.vectorDataLength + " not matching size = " + fieldEntry.size + " * (dims=" + dimension + " + 16" + ") = " + numQuantizedVectorBytes);
        }
    }

    public override FlatVectorsScorer GetFlatVectorScorer(string field)
    {
        return vectorScorer;
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fi.similarityFunction, LoadQuantizedVectorValues(fi), target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        return rawVectorsReader.GetRandomVectorScorer(field, target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, short[] target)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fi.similarityFunction, LoadQuantizedVectorValues(fi), target);
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        rawVectorsReader.CheckIntegrity(merge);
        CodecUtil.ChecksumEntireFile(quantizedVectorData, merge);
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return WithQuantized(field, () => rawVectorsReader.GetFloatVectorValues(field));
    }

    public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return WithQuantized(field, () => rawVectorsReader.GetFloatVectorValues(field, access));
    }

    /// <summary>
    /// The raw vectors of {@code field} paired with its quantized vectors.
    /// </summary>
    private FloatVectorValues WithQuantized(string field, IOSupplier<FloatVectorValues> rawValues)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        if (fi.vectorEncoding != VectorEncoding.FLOAT32)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.vectorEncoding + " expected: " + VectorEncoding.FLOAT32);
        }

        FloatVectorValues rawFloatVectorValues = rawValues();

        OffHeapScalarQuantizedVectorValues sqvv = LoadQuantizedVectorValues(fi);

        if (rawFloatVectorValues.Size() == 0)
        {
            // Full-precision vectors were dropped. Wrap the dequantizing read view with sqvv so scorer()
            // stays quantized (as in the full-precision branch) while vectorValue()/rescorer()
            // dequantize.
            // Passing the dequantized view straight to a scorer would misroute to the non-quantized flat
            // scorer over the quantized slice.
            FloatVectorValues dequantizedRawVectorValues = OffHeapScalarQuantizedFloatVectorValues.Load(fi.ordToDocDISIReaderConfiguration, fi.dimension, fi.size, fi.scalarEncoding, fi.similarityFunction, vectorScorer, fi.centroid, fi.vectorDataOffset, fi.vectorDataLength, quantizedVectorData);
            return new ScalarQuantizedVectorValues(dequantizedRawVectorValues, sqvv);
        }

        return new ScalarQuantizedVectorValues(rawFloatVectorValues, sqvv);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        return rawVectorsReader.GetByteVectorValues(field);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        if (fi.vectorEncoding != VectorEncoding.FLOAT16)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.vectorEncoding + " expected: " + VectorEncoding.FLOAT16);
        }

        Float16VectorValues rawFloat16VectorValues = rawVectorsReader.GetFloat16VectorValues(field);

        OffHeapScalarQuantizedVectorValues sqvv = LoadQuantizedVectorValues(fi);

        if (rawFloat16VectorValues.Size() == 0)
        {
            // The raw float16 vectors were dropped, so reads reconstruct values by dequantizing. Pair
            // that view with sqvv so scorer() scores in quantized space while vectorValue() and
            // rescorer() dequantize.
            Float16VectorValues dequantizedRawVectorValues = OffHeapScalarQuantizedFloat16VectorValues.Load(fi.ordToDocDISIReaderConfiguration, fi.dimension, fi.size, fi.scalarEncoding, fi.similarityFunction, vectorScorer, fi.centroid, fi.vectorDataOffset, fi.vectorDataLength, quantizedVectorData);
            return new ScalarQuantizedFloat16VectorValues(dequantizedRawVectorValues, sqvv);
        }

        return new ScalarQuantizedFloat16VectorValues(rawFloat16VectorValues, sqvv);
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        rawVectorsReader.Search(field, target, knnCollector, acceptDocs);
    }

    public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (knnCollector.K() == 0)
            return;
        ExhaustiveBulkScore(GetRandomVectorScorer(field, target), knnCollector, acceptDocs);
    }

    public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (knnCollector.K() == 0)
            return;
        ExhaustiveBulkScore(GetRandomVectorScorer(field, target), knnCollector, acceptDocs);
    }

    /// <summary>
    /// Scores every accepted vector with the given scorer, collecting into {@code knnCollector}.
    /// Scoring happens in batches of {@link #EXHAUSTIVE_BULK_SCORE_ORDS} ordinals.
    /// </summary>
    private static void ExhaustiveBulkScore(RandomVectorScorer scorer, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (scorer == null)
            return;
        Bits acceptedOrds = scorer.GetAcceptOrds(acceptDocs.Bits());
        int[] ords = new int[EXHAUSTIVE_BULK_SCORE_ORDS];
        float[] scores = new float[EXHAUSTIVE_BULK_SCORE_ORDS];
        int numOrds = 0;
        int numVectors = scorer.MaxOrd();
        for (int i = 0; i < numVectors; i++)
        {
            if (acceptedOrds == null || acceptedOrds[i])
            {
                if (knnCollector.EarlyTerminated())
                {
                    break;
                }

                ords[numOrds++] = i;
                if (numOrds == ords.Length)
                {
                    knnCollector.IncVisitedCount(numOrds);
                    if (scorer.BulkScore(ords, scores, numOrds) > knnCollector.MinCompetitiveSimilarity())
                    {
                        for (int j = 0; j < numOrds; j++)
                        {
                            knnCollector.Collect(scorer.OrdToDoc(ords[j]), scores[j]);
                        }
                    }

                    numOrds = 0;
                }
            }
        }

        if (numOrds > 0)
        {
            knnCollector.IncVisitedCount(numOrds);
            if (scorer.BulkScore(ords, scores, numOrds) > knnCollector.MinCompetitiveSimilarity())
            {
                for (int j = 0; j < numOrds; j++)
                {
                    knnCollector.Collect(scorer.OrdToDoc(ords[j]), scores[j]);
                }
            }
        }
    }

    public override void Dispose()
    {
        IOUtils.Dispose(quantizedVectorData, rawVectorsReader);
    }

    public override long RamBytesUsed()
    {
        long size = SHALLOW_SIZE;
        size += RamUsageEstimator.SizeOfMap(fields, RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldEntry)));
        size += rawVectorsReader.RamBytesUsed();
        return size;
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        var raw = rawVectorsReader.GetOffHeapByteSize(fieldInfo);
        var fieldEntry = fields.GetValueOrDefault(fieldInfo.name);
        if (fieldEntry == null)
        {
            if (Asserts.Enabled && !(fieldInfo.GetVectorEncoding() == VectorEncoding.BYTE))
                throw new InvalidOperationException("fieldInfo.GetVectorEncoding()==VectorEncoding.BYTE");
            return raw;
        }

        var quant = Map.Of(VECTOR_DATA_EXTENSION, fieldEntry.vectorDataLength);
        return KnnVectorsReader.MergeOffHeapByteSizeMaps(raw, quant);
    }

    public override int GetVectorCount(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        FieldEntry fieldEntry = fields.GetValueOrDefault(fieldInfo.name);
        if (fieldEntry == null)
        {
            if (Asserts.Enabled && !(fieldInfo.GetVectorEncoding() == VectorEncoding.BYTE))
                throw new InvalidOperationException("fieldInfo.GetVectorEncoding()==VectorEncoding.BYTE");
            return rawVectorsReader.GetVectorCount(fieldInfo);
        }

        return fieldEntry.size;
    }

    public virtual float[] GetCentroid(string field)
    {
        FieldEntry fieldEntry = fields.GetValueOrDefault(field);
        if (fieldEntry != null)
        {
            return fieldEntry.centroid;
        }

        return null;
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, fileExtension);
        IndexInput @in = state.directory.OpenInput(fileName, context);
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene104ScalarQuantizedVectorsFormat.VERSION_START, Lucene104ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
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

    private FieldEntry ReadField(IndexInput input, FieldInfo info)
    {
        VectorEncoding vectorEncoding = ReadVectorEncoding(input);
        VectorSimilarityFunction similarityFunction = ReadSimilarityFunction(input);
        if (similarityFunction != info.GetVectorSimilarityFunction())
        {
            throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.name + "\"; " + similarityFunction + " != " + info.GetVectorSimilarityFunction());
        }

        return FieldEntry.Create(input, vectorEncoding, info.GetVectorSimilarityFunction());
    }

    public virtual QuantizedByteVectorValues GetQuantizedVectorValues(string field)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        if (fi.vectorEncoding.IsFloatingPoint() == false)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.vectorEncoding + " expected: " + VectorEncoding.FLOAT32 + " or " + VectorEncoding.FLOAT16);
        }

        return LoadQuantizedVectorValues(fi);
    }

    private OffHeapScalarQuantizedVectorValues LoadQuantizedVectorValues(FieldEntry fi)
    {

        return OffHeapScalarQuantizedVectorValues.Load(fi.ordToDocDISIReaderConfiguration, fi.dimension, fi.size, new OptimizedScalarQuantizer(fi.similarityFunction), fi.scalarEncoding, fi.similarityFunction, vectorScorer, fi.centroid, fi.centroidDP, fi.vectorDataOffset, fi.vectorDataLength, quantizedVectorData);
    }

    public virtual ScalarQuantizer GetQuantizationState(string fieldName)
    {
        return null;
    }

    public virtual CloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState)
    {
        FieldEntry fi = fields.GetValueOrDefault(fieldInfo.name);
        if (fi == null)
        {
            return null;
        }

        QuantizedByteVectorValues vectorValues = GetQuantizedVectorValues(fieldInfo.name);
        if (fi.scalarEncoding.IsAsymmetric() == false)
        {
            RandomVectorScorerSupplier supplier = vectorScorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), vectorValues);
            return CloseableRandomVectorScorerSupplier.Create(supplier, vectorValues.Size(), WrapperUtils.Create (() =>
            {
            }));
        }

        FloatVectorValues floatVectorValues = fieldInfo.GetVectorEncoding() == VectorEncoding.FLOAT16 ? new Lucene104ScalarQuantizedVectorsWriter.Float16AsFloatVectorValues(GetFloat16VectorValues(fieldInfo.name)) : GetFloatVectorValues(fieldInfo.name);
        if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.COSINE)
        {
            // the index side of this segment was quantized from normalized vectors, the query side must
            // be too
            floatVectorValues = new NormalizedFloatVectorValues(floatVectorValues);
        }

        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction());
        string tempScoreQuantizedVectorName = null;
        DocsWithFieldSet docsWithField;
        try
        {
            using (Lucene.Store.IndexOutput tempScoreQuantizedVector = segmentWriteState.directory.CreateTempOutput(segmentWriteState.segmentInfo.name, "queries", segmentWriteState.context))
            {
                tempScoreQuantizedVectorName = tempScoreQuantizedVector.GetName();
                docsWithField = WriteBinarizedQueryData(vectorValues, fi.scalarEncoding, tempScoreQuantizedVector, floatVectorValues, quantizer);
                CodecUtil.WriteFooter(tempScoreQuantizedVector);
            }
        }
        catch (Exception t)
        {
            if (tempScoreQuantizedVectorName != null)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, segmentWriteState.directory, tempScoreQuantizedVectorName);
            }

            throw;
        }

        if (Asserts.Enabled && !(docsWithField.Cardinality() == vectorValues.Size()))
            throw new InvalidOperationException("docsWithField.Cardinality()==vectorValues.Size()");
        return MergeScorerSupplier(fieldInfo, vectorValues, vectorScorer, segmentWriteState.directory, segmentWriteState.context, tempScoreQuantizedVectorName);
    }

    /// <summary>
    /// Builds a supplier that scores query-side records in {@code queryDataName} against the segment's
    /// own {@code indexVectors}. The query records use the layout written by {@link
    /// #writeBinarizedQueryData}.
    ///
    /// <p>This method takes ownership of the file. The returned supplier deletes it when closed, and
    /// this method deletes it if supplier construction fails.
    /// </summary>
    internal static CloseableRandomVectorScorerSupplier MergeScorerSupplier(FieldInfo fieldInfo, QuantizedByteVectorValues indexVectors, Lucene104ScalarQuantizedVectorScorer vectorScorer, Lucene.Store.Directory directory, Lucene.Store.IOContext context, string queryDataName)
    {
        IndexInput queryData = null;
        try
        {
            queryData = directory.OpenInput(queryDataName, context);
            // Query-side and index-side data contain one record per field vector.
            OffHeapScalarQuantizedVectorValues queryVectors = new OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues(true, fieldInfo.GetVectorDimension(), indexVectors.Size(), indexVectors.GetCentroid(), indexVectors.GetCentroidDP(), new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction()), indexVectors.GetScalarEncoding(), fieldInfo.GetVectorSimilarityFunction(), vectorScorer, queryData);
            RandomVectorScorerSupplier scorerSupplier = vectorScorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), queryVectors, indexVectors);
            IndexInput queryDataInput = queryData;
            return CloseableRandomVectorScorerSupplier.Create(scorerSupplier, indexVectors.Size(), WrapperUtils.Create(() =>
            {
                try
                {
                    IOUtils.Dispose(queryDataInput);
                }
                finally
                {
                    IOUtils.DeleteFilesIgnoringExceptions(directory, queryDataName);
                }
            }));
        }
        catch (Exception t)
        {
            try
            {
                IOUtils.CloseWhileSuppressingExceptions(t, queryData);
            }
            finally
            {
                IOUtils.DeleteFilesIgnoringExceptions(directory, queryDataName);
            }

            throw;
        }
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
            WriteQueryRecord(binarizedQueryData, quantizationScratch, toQuery, r);
        }

        return docsWithField;
    }

    public record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, int size, ScalarEncoding scalarEncoding, float[] centroid, float centroidDP, OrdToDocDISIReaderConfiguration ordToDocDISIReaderConfiguration)
    {
        internal static FieldEntry Create(IndexInput input, VectorEncoding vectorEncoding, VectorSimilarityFunction similarityFunction)
        {
            int dimension = input.ReadVInt();
            long vectorDataOffset = input.ReadVLong();
            long vectorDataLength = input.ReadVLong();
            int size = input.ReadVInt();
            float[] centroid;
            float centroidDP = 0;
            ScalarEncoding scalarEncoding = ScalarEncoding.UNSIGNED_BYTE;
            if (size > 0)
            {
                int wireNumber = input.ReadVInt();
                scalarEncoding = ScalarEncodingUtils.FromWireNumber(wireNumber).OrElseThrow((() => new InvalidOperationException("Could not get ScalarEncoding from wire number: " + wireNumber)));
                centroid = new float[dimension];
                input.ReadFloats(centroid, 0, dimension);
                centroidDP = FloatUtils.IntBitsToFloat(input.ReadInt());
            }
            else
            {
                centroid = null;
            }

            OrdToDocDISIReaderConfiguration conf = OrdToDocDISIReaderConfiguration.FromStoredMeta(input, size);
            return new FieldEntry(similarityFunction, vectorEncoding, dimension, vectorDataOffset, vectorDataLength, size, scalarEncoding, centroid, centroidDP, conf);
        }
    }

    /// <summary>
    /// Vector values holding row and quantized vector values
    /// </summary>
    protected internal sealed class ScalarQuantizedVectorValues : FloatVectorValues
    {
        private readonly FloatVectorValues rawVectorValues;
        private readonly QuantizedByteVectorValues quantizedVectorValues;
        internal ScalarQuantizedVectorValues(FloatVectorValues rawVectorValues, QuantizedByteVectorValues quantizedVectorValues)
        {
            this.rawVectorValues = rawVectorValues;
            this.quantizedVectorValues = quantizedVectorValues;
        }

        public override int Dimension()
        {
            return rawVectorValues.Dimension();
        }

        public override int Size()
        {
            return rawVectorValues.Size();
        }

        public override float[] VectorValue(int ord)
        {
            return rawVectorValues.VectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            // vectorValue()/rescorer() read the raw full-precision vectors, so prefetch those.
            return rawVectorValues.Prefetch(ord, count);
        }

        public override ScalarQuantizedVectorValues Copy()
        {
            return new ScalarQuantizedVectorValues(rawVectorValues.Copy(), quantizedVectorValues.Copy());
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return rawVectorValues.GetAcceptOrds(acceptDocs);
        }

        public override int OrdToDoc(int ord)
        {
            return rawVectorValues.OrdToDoc(ord);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return rawVectorValues.GetEnumerator();
        }

        public override VectorScorer Scorer(float[] query)
        {
            return quantizedVectorValues.Scorer(query);
        }

        public override VectorScorer Rescorer(float[] target)
        {
            return rawVectorValues.Rescorer(target);
        }

        internal QuantizedByteVectorValues GetQuantizedVectorValues()
        {
            return quantizedVectorValues;
        }
    }

    /// <summary>
    /// Vector values holding raw and quantized vector values
    /// </summary>
    protected internal sealed class ScalarQuantizedFloat16VectorValues : Float16VectorValues
    {
        private readonly Float16VectorValues rawVectorValues;
        private readonly QuantizedByteVectorValues quantizedVectorValues;

        internal ScalarQuantizedFloat16VectorValues(Float16VectorValues rawVectorValues, QuantizedByteVectorValues quantizedVectorValues)
        {
            this.rawVectorValues = rawVectorValues;
            this.quantizedVectorValues = quantizedVectorValues;
        }

        public override int Dimension()
        {
            return rawVectorValues.Dimension();
        }

        public override int Size()
        {
            return rawVectorValues.Size();
        }

        public override short[] VectorValue(int ord)
        {
            return rawVectorValues.VectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            return rawVectorValues.Prefetch(ord, count);
        }

        public override ScalarQuantizedFloat16VectorValues Copy()
        {
            return new ScalarQuantizedFloat16VectorValues(rawVectorValues.Copy(), quantizedVectorValues.Copy());
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return rawVectorValues.GetAcceptOrds(acceptDocs);
        }

        public override int OrdToDoc(int ord)
        {
            return rawVectorValues.OrdToDoc(ord);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return rawVectorValues.GetEnumerator();
        }

        public override VectorScorer Scorer(short[] query)
        {
            return quantizedVectorValues.Scorer(query);
        }

        public override VectorScorer Rescorer(short[] target)
        {
            return rawVectorValues.Rescorer(target);
        }

        internal QuantizedByteVectorValues GetQuantizedVectorValues()
        {
            return quantizedVectorValues;
        }
    }

    Lucene.Util.Quantization.BaseQuantizedByteVectorValues Lucene.Util.Quantization.QuantizedVectorsReader.GetQuantizedVectorValues(string fieldName)
    {
        return GetQuantizedVectorValues(fieldName);
    }
}
