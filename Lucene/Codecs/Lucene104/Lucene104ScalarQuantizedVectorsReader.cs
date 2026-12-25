using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Reader for scalar quantized vectors in the Lucene 10.4 format.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene104ScalarQuantizedVectorsReader : FlatVectorsReader, IQuantizedVectorsReader
{
    private static readonly long ShallowSize = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene104ScalarQuantizedVectorsReader));
    private readonly Dictionary<string, FieldEntry> fields;
    private readonly IndexInput quantizedVectorData;
    private readonly FlatVectorsReader rawVectorsReader;
    private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
    public static readonly int ExhaustiveBulkScoreOrds = 64;
    public Lucene104ScalarQuantizedVectorsReader(SegmentReadState state, FlatVectorsReader rawVectorsReader, Lucene104ScalarQuantizedVectorScorer vectorsScorer)
    {
        this.fields = new Dictionary<string, FieldEntry>();
        this.vectorScorer = vectorsScorer;
        this.rawVectorsReader = rawVectorsReader;
        int versionMeta = -1;
        string metaFileName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, Lucene104ScalarQuantizedVectorsFormat.MetaExtension);
        try
        {
            using (ChecksumIndexInput meta = state.Directory.OpenChecksumInput(metaFileName))
            {
                Exception priorE = null;
                try
                {
                    versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene104ScalarQuantizedVectorsFormat.MetaCodecName, Lucene104ScalarQuantizedVectorsFormat.VersionStart, Lucene104ScalarQuantizedVectorsFormat.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                    ReadFields(meta, state.FieldInfos);
                }
                catch (Exception exception)
                {
                    priorE = exception;
                }
                finally
                {
                    CodecUtil.CheckFooter(meta, priorE);
                }

                quantizedVectorData = OpenDataInput(state, versionMeta, VectorDataExtension, Lucene104ScalarQuantizedVectorsFormat.VectorDataCodecName, /* how these are read is up to whoever wraps this format */ state.Context.Union(FileTypeHint.Data, FileDataHint.KnnVectors));
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    /// <summary>
    /// Copy constructor for <see cref="GetMergeInstance()"/>: the copy shares <c>reader</c>'s open state
    /// and reads raw vectors through <c>rawVectorsReader</c>, normally the original raw reader's
    /// merge instance. It is used only by the merging thread and is never closed: <see cref="FinishMerge()"/> releases the raw merge instance.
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
    /// subclass must override this method and build its own copy through the copy constructor, or its merge instance will be a plain <c>Lucene104ScalarQuantizedVectorsReader</c>.
    /// </summary>
    public override FlatVectorsReader GetMergeInstance()
    {
        return new Lucene104ScalarQuantizedVectorsReader(this, rawVectorsReader.GetMergeInstance());
    }

    public override void FinishMerge()
    {
        rawVectorsReader.FinishMerge();
    }

    private void ReadFields(ChecksumIndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.GetFieldInfo(fieldNumber);
            if (info == null)
            {
                throw new CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = ReadField(meta, info);
            ValidateFieldEntry(info, fieldEntry);
            fields.Put(info.Name, fieldEntry);
        }
    }

    internal static void ValidateFieldEntry(FieldInfo info, FieldEntry fieldEntry)
    {
        int dimension = info.VectorDimension;
        if (dimension != fieldEntry.Dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.Name + "\"; " + dimension + " != " + fieldEntry.Dimension);
        }

        long numQuantizedVectorBytes = checked((fieldEntry.ScalarEncoding.GetDocPackedLength(dimension) + (sizeof(float) * 3) + sizeof(int)) * (long)fieldEntry.Size);
        if (numQuantizedVectorBytes != fieldEntry.VectorDataLength)
        {
            throw new InvalidOperationException("vector data length " + fieldEntry.VectorDataLength + " not matching size = " + fieldEntry.Size + " * (dims=" + dimension + " + 16" + ") = " + numQuantizedVectorBytes);
        }
    }

    public override IFlatVectorsScorer GetFlatVectorScorer(string field)
    {
        return vectorScorer;
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fi.SimilarityFunction, LoadQuantizedVectorValues(fi), target);
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        return rawVectorsReader.GetRandomVectorScorer(field, target);
    }

    public override IRandomVectorScorer GetRandomVectorScorer(string field, short[] target)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fi.SimilarityFunction, LoadQuantizedVectorValues(fi), target);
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
    /// The raw vectors of <c>field</c> paired with its quantized vectors.
    /// </summary>
    private FloatVectorValues WithQuantized(string field, IOSupplier<FloatVectorValues> rawValues)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        if (fi.VectorEncoding != VectorEncoding.Float32)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.VectorEncoding.Name() + " expected: " + VectorEncoding.Float32.Name());
        }

        FloatVectorValues rawFloatVectorValues = rawValues();

        OffHeapScalarQuantizedVectorValues sqvv = LoadQuantizedVectorValues(fi);

        if (rawFloatVectorValues.Count == 0)
        {
            // Full-precision vectors were dropped. Wrap the dequantizing read view with sqvv so GetScorer()
            // stays quantized (as in the full-precision branch) while vectorValue()/rescorer()
            // dequantize.
            // Passing the dequantized view straight to a scorer would misroute to the non-quantized flat
            // scorer over the quantized slice.
            FloatVectorValues dequantizedRawVectorValues = OffHeapScalarQuantizedFloatVectorValues.Load(fi.OrdToDocDISIReaderConfiguration, fi.Dimension, fi.Size, fi.ScalarEncoding, fi.SimilarityFunction, vectorScorer, fi.Centroid, fi.VectorDataOffset, fi.VectorDataLength, quantizedVectorData);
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

        if (fi.VectorEncoding != VectorEncoding.Float16)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.VectorEncoding.Name() + " expected: " + VectorEncoding.Float16.Name());
        }

        Float16VectorValues rawFloat16VectorValues = rawVectorsReader.GetFloat16VectorValues(field);

        OffHeapScalarQuantizedVectorValues sqvv = LoadQuantizedVectorValues(fi);

        if (rawFloat16VectorValues.Count == 0)
        {
            // The raw float16 vectors were dropped, so reads reconstruct values by dequantizing. Pair
            // that view with sqvv so GetScorer() scores in quantized space while vectorValue() and
            // rescorer() dequantize.
            Float16VectorValues dequantizedRawVectorValues = OffHeapScalarQuantizedFloat16VectorValues.Load(fi.OrdToDocDISIReaderConfiguration, fi.Dimension, fi.Size, fi.ScalarEncoding, fi.SimilarityFunction, vectorScorer, fi.Centroid, fi.VectorDataOffset, fi.VectorDataLength, quantizedVectorData);
            return new ScalarQuantizedFloat16VectorValues(dequantizedRawVectorValues, sqvv);
        }

        return new ScalarQuantizedFloat16VectorValues(rawFloat16VectorValues, sqvv);
    }

    public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        rawVectorsReader.Search(field, target, knnCollector, acceptDocs);
    }

    public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (knnCollector.K == 0)
            return;
        ExhaustiveBulkScore(GetRandomVectorScorer(field, target), knnCollector, acceptDocs);
    }

    public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (knnCollector.K == 0)
            return;
        ExhaustiveBulkScore(GetRandomVectorScorer(field, target), knnCollector, acceptDocs);
    }

    /// <summary>
    /// Scores every accepted vector with the given scorer, collecting into <c>knnCollector</c>.
    /// Scoring happens in batches of <see cref="ExhaustiveBulkScoreOrds"/> ordinals.
    /// </summary>
    private static void ExhaustiveBulkScore(IRandomVectorScorer scorer, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        if (scorer == null)
            return;
        IBits acceptedOrds = scorer.GetAcceptOrds(acceptDocs.GetBits());
        int[] ords = new int[ExhaustiveBulkScoreOrds];
        float[] scores = new float[ExhaustiveBulkScoreOrds];
        int numOrds = 0;
        int numVectors = scorer.MaxOrd;
        for (int i = 0; i < numVectors; i++)
        {
            if (acceptedOrds == null || acceptedOrds[i])
            {
                if (knnCollector.EarlyTerminated)
                {
                    break;
                }

                ords[numOrds++] = i;
                if (numOrds == ords.Length)
                {
                    knnCollector.IncVisitedCount(numOrds);
                    if (scorer.BulkScore(ords, scores, numOrds) > knnCollector.MinCompetitiveSimilarity)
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
            if (scorer.BulkScore(ords, scores, numOrds) > knnCollector.MinCompetitiveSimilarity)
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

    public override long RamBytesUsed
    {
        get
        {
            long size = ShallowSize;
            size += RamUsageEstimator.SizeOfMap(fields, RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldEntry)));
            size += rawVectorsReader.RamBytesUsed;
            return size;
        }
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        var raw = rawVectorsReader.GetOffHeapByteSize(fieldInfo);
        var fieldEntry = fields.GetValueOrDefault(fieldInfo.Name);
        if (fieldEntry == null)
        {
            if (Asserts.Enabled && !(fieldInfo.VectorEncoding == VectorEncoding.Byte))
                throw new InvalidOperationException("fieldInfo.GetVectorEncoding()==VectorEncoding.BYTE");
            return raw;
        }

        var quant = Map.Of(VectorDataExtension, fieldEntry.VectorDataLength);
        return KnnVectorsReader.MergeOffHeapByteSizeMaps(raw, quant);
    }

    public override int GetVectorCount(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        FieldEntry fieldEntry = fields.GetValueOrDefault(fieldInfo.Name);
        if (fieldEntry == null)
        {
            if (Asserts.Enabled && !(fieldInfo.VectorEncoding == VectorEncoding.Byte))
                throw new InvalidOperationException("fieldInfo.GetVectorEncoding()==VectorEncoding.BYTE");
            return rawVectorsReader.GetVectorCount(fieldInfo);
        }

        return fieldEntry.Size;
    }

    public virtual float[] GetCentroid(string field)
    {
        FieldEntry fieldEntry = fields.GetValueOrDefault(field);
        if (fieldEntry != null)
        {
            return fieldEntry.Centroid;
        }

        return null;
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, fileExtension);
        IndexInput @in = state.Directory.OpenInput(fileName, context);
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene104ScalarQuantizedVectorsFormat.VersionStart, Lucene104ScalarQuantizedVectorsFormat.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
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

    private FieldEntry ReadField(IndexInput input, FieldInfo info)
    {
        VectorEncoding vectorEncoding = ReadVectorEncoding(input);
        VectorSimilarityFunction similarityFunction = ReadSimilarityFunction(input);
        if (similarityFunction != info.VectorSimilarityFunction)
        {
            throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.Name + "\"; " + similarityFunction.Name() + " != " + info.VectorSimilarityFunction.Name());
        }

        return FieldEntry.Create(input, vectorEncoding, info.VectorSimilarityFunction);
    }

    public virtual QuantizedByteVectorValues GetQuantizedVectorValues(string field)
    {
        FieldEntry fi = fields.GetValueOrDefault(field);
        if (fi == null)
        {
            return null;
        }

        if (fi.VectorEncoding.IsFloatingPoint() == false)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fi.VectorEncoding.Name() + " expected: " + VectorEncoding.Float32.Name() + " or " + VectorEncoding.Float16.Name());
        }

        return LoadQuantizedVectorValues(fi);
    }

    private OffHeapScalarQuantizedVectorValues LoadQuantizedVectorValues(FieldEntry fi)
    {
        return OffHeapScalarQuantizedVectorValues.Load(fi.OrdToDocDISIReaderConfiguration, fi.Dimension, fi.Size, new OptimizedScalarQuantizer(fi.SimilarityFunction), fi.ScalarEncoding, fi.SimilarityFunction, vectorScorer, fi.Centroid, fi.CentroidDP, fi.VectorDataOffset, fi.VectorDataLength, quantizedVectorData);
    }

    public virtual ScalarQuantizer GetQuantizationState(string fieldName)
    {
        return null;
    }

    public virtual ICloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState)
    {
        FieldEntry fi = fields.GetValueOrDefault(fieldInfo.Name);
        if (fi == null)
        {
            return null;
        }

        QuantizedByteVectorValues vectorValues = GetQuantizedVectorValues(fieldInfo.Name);
        if (fi.ScalarEncoding.IsAsymmetric() == false)
        {
            IRandomVectorScorerSupplier supplier = vectorScorer.GetRandomVectorScorerSupplier(fieldInfo.VectorSimilarityFunction, vectorValues);
            return ICloseableRandomVectorScorerSupplier.Create(supplier, vectorValues.Count, WrapperUtils.Create(() =>
            {
            }));
        }

        FloatVectorValues floatVectorValues = fieldInfo.VectorEncoding == VectorEncoding.Float16 ? new Lucene104ScalarQuantizedVectorsWriter.Float16AsFloatVectorValues(GetFloat16VectorValues(fieldInfo.Name)) : GetFloatVectorValues(fieldInfo.Name);
        if (fieldInfo.VectorSimilarityFunction == VectorSimilarityFunction.Cosine)
        {
            // the index side of this segment was quantized from normalized vectors, the query side must
            // be too
            floatVectorValues = new NormalizedFloatVectorValues(floatVectorValues);
        }

        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.VectorSimilarityFunction);
        string tempScoreQuantizedVectorName = null;
        DocsWithFieldSet docsWithField;
        try
        {
            using (IndexOutput tempScoreQuantizedVector = segmentWriteState.Directory.CreateTempOutput(segmentWriteState.SegmentInfo.Name, "queries", segmentWriteState.Context))
            {
                tempScoreQuantizedVectorName = tempScoreQuantizedVector.Name;
                docsWithField = WriteBinarizedQueryData(vectorValues, fi.ScalarEncoding, tempScoreQuantizedVector, floatVectorValues, quantizer);
                CodecUtil.WriteFooter(tempScoreQuantizedVector);
            }
        }
        catch (Exception t)
        {
            if (tempScoreQuantizedVectorName != null)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, segmentWriteState.Directory, tempScoreQuantizedVectorName);
            }

            throw;
        }

        if (Asserts.Enabled && !(docsWithField.Cardinality() == vectorValues.Count))
            throw new InvalidOperationException("docsWithField.Cardinality()==vectorValues.Size()");
        return MergeScorerSupplier(fieldInfo, vectorValues, vectorScorer, segmentWriteState.Directory, segmentWriteState.Context, tempScoreQuantizedVectorName);
    }

    /// <summary>
    /// <para>
    /// Builds a supplier that scores query-side records in <c>queryDataName</c> against the segment's
    /// own <c>indexVectors</c>. The query records use the layout written by <see cref="WriteBinarizedQueryData"/>.
    /// </para>
    /// <para>
    /// This method takes ownership of the file. The returned supplier deletes it when closed, and
    /// this method deletes it if supplier construction fails.
    /// </para>
    /// </summary>
    internal static ICloseableRandomVectorScorerSupplier MergeScorerSupplier(FieldInfo fieldInfo, QuantizedByteVectorValues indexVectors, Lucene104ScalarQuantizedVectorScorer vectorScorer, Directory directory, IOContext context, string queryDataName)
    {
        IndexInput queryData = null;
        try
        {
            queryData = directory.OpenInput(queryDataName, context);
            // Query-side and index-side data contain one record per field vector.
            OffHeapScalarQuantizedVectorValues queryVectors = new OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues(true, fieldInfo.VectorDimension, indexVectors.Count, indexVectors.Centroid, indexVectors.CentroidDP, new OptimizedScalarQuantizer(fieldInfo.VectorSimilarityFunction), indexVectors.ScalarEncoding, fieldInfo.VectorSimilarityFunction, vectorScorer, queryData);
            IRandomVectorScorerSupplier scorerSupplier = vectorScorer.GetRandomVectorScorerSupplier(fieldInfo.VectorSimilarityFunction, queryVectors, indexVectors);
            IndexInput queryDataInput = queryData;
            return ICloseableRandomVectorScorerSupplier.Create(scorerSupplier, indexVectors.Count, WrapperUtils.Create(() =>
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

    internal static DocsWithFieldSet WriteBinarizedQueryData(QuantizedByteVectorValues quantizedByteVectorValues, ScalarEncoding encoding, IndexOutput binarizedQueryData, FloatVectorValues floatVectorValues, OptimizedScalarQuantizer binaryQuantizer)
    {
        if (encoding.IsAsymmetric() == false)
        {
            throw new ArgumentException("encoding and queryEncoding must be different");
        }

        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        int discretizedDims = encoding.GetDiscreteDimensions(floatVectorValues.Dimension);
        byte[] quantizationScratch = new byte[discretizedDims];
        byte[] toQuery = new byte[encoding.GetQueryPackedLength(discretizedDims)];
        KnnVectorValues.DocIndexIterator iterator = floatVectorValues.GetIterator();
        for (int docV = iterator.NextDoc(); docV != NoMoreDocs; docV = iterator.NextDoc())
        {
            // write index vector
            OptimizedScalarQuantizer.QuantizationResult r = binaryQuantizer.ScalarQuantize(floatVectorValues.GetVectorValue(iterator.Index), quantizationScratch, encoding.GetQueryBits(), quantizedByteVectorValues.Centroid);
            docsWithField.Add(docV);
            WriteQueryRecord(binarizedQueryData, quantizationScratch, toQuery, r);
        }

        return docsWithField;
    }

    internal record FieldEntry(VectorSimilarityFunction SimilarityFunction, VectorEncoding VectorEncoding, int Dimension, long VectorDataOffset, long VectorDataLength, int Size, ScalarEncoding ScalarEncoding, float[] Centroid, float CentroidDP, OrdToDocDISIReaderConfiguration OrdToDocDISIReaderConfiguration)
    {
        internal static FieldEntry Create(IndexInput input, VectorEncoding vectorEncoding, VectorSimilarityFunction similarityFunction)
        {
            int dimension = input.ReadVInt();
            long vectorDataOffset = input.ReadVLong();
            long vectorDataLength = input.ReadVLong();
            int size = input.ReadVInt();
            float[] centroid;
            float centroidDP = 0;
            ScalarEncoding scalarEncoding = ScalarEncoding.UnsignedByte;
            if (size > 0)
            {
                int wireNumber = input.ReadVInt();
                scalarEncoding = ScalarEncodingUtils.FromWireNumber(wireNumber).OrElseThrow(() => new InvalidOperationException("Could not get ScalarEncoding from wire number: " + wireNumber));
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

        public override int Dimension => rawVectorValues.Dimension;

        public override int Count => rawVectorValues.Count;

        public override float[] GetVectorValue(int ord)
        {
            return rawVectorValues.GetVectorValue(ord);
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

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return rawVectorValues.GetAcceptOrds(acceptDocs);
        }

        public override int OrdToDoc(int ord)
        {
            return rawVectorValues.OrdToDoc(ord);
        }

        public override DocIndexIterator GetIterator()
        {
            return rawVectorValues.GetIterator();
        }

        public override IVectorScorer GetScorer(float[] query)
        {
            return quantizedVectorValues.GetScorer(query);
        }

        public override IVectorScorer GetRescorer(float[] target)
        {
            return rawVectorValues.GetRescorer(target);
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

        public override int Dimension => rawVectorValues.Dimension;

        public override int Count => rawVectorValues.Count;

        public override short[] GetVectorValue(int ord)
        {
            return rawVectorValues.GetVectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            return rawVectorValues.Prefetch(ord, count);
        }

        public override ScalarQuantizedFloat16VectorValues Copy()
        {
            return new ScalarQuantizedFloat16VectorValues(rawVectorValues.Copy(), quantizedVectorValues.Copy());
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return rawVectorValues.GetAcceptOrds(acceptDocs);
        }

        public override int OrdToDoc(int ord)
        {
            return rawVectorValues.OrdToDoc(ord);
        }

        public override DocIndexIterator GetIterator()
        {
            return rawVectorValues.GetIterator();
        }

        public override IVectorScorer GetScorer(short[] query)
        {
            return quantizedVectorValues.GetScorer(query);
        }

        public override IVectorScorer GetRescorer(short[] target)
        {
            return rawVectorValues.GetRescorer(target);
        }

        internal QuantizedByteVectorValues GetQuantizedVectorValues()
        {
            return quantizedVectorValues;
        }
    }

    BaseQuantizedByteVectorValues IQuantizedVectorsReader.GetQuantizedVectorValues(string fieldName)
    {
        return GetQuantizedVectorValues(fieldName);
    }
}
