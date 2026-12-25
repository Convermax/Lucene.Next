using System.Runtime.InteropServices;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Documents.Columns;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using static Lucene.Codecs.KnnVectorsWriter.MergedVectorValues;
using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.RamUsageEstimator;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Writes quantized vector values and metadata to index segments in the format for Lucene 10.4.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene104ScalarQuantizedVectorsWriter : FlatVectorsWriter
{
    private static readonly long ShallowRamBytesUsed = ShallowSizeOfInstance(typeof(Lucene104ScalarQuantizedVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly IList<IFieldWriter> fields = new List<IFieldWriter>();
    private readonly IndexOutput meta, vectorData;
    private readonly ScalarEncoding encoding;
    private readonly FlatVectorsWriter rawVectorDelegate;
    private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;
    private bool finished;
    /// <summary>
    /// Creates a writer that quantizes merged vectors on the merging thread.
    /// </summary>
    public Lucene104ScalarQuantizedVectorsWriter(SegmentWriteState state, ScalarEncoding encoding, FlatVectorsWriter rawVectorDelegate, Lucene104ScalarQuantizedVectorScorer vectorsScorer) : this(state, encoding, rawVectorDelegate, vectorsScorer, 1, null)
    {
    }

    /// <summary>
    /// Creates a writer that quantizes merged vectors on <c>numMergeWorkers</c> tasks, as the HNSW
    /// graph merge does.
    /// </summary>
    /// <param name="numMergeWorkers">tasks that quantize the vectors of a merged field; 1 quantizes them on
    /// the merging thread</param>
    /// <param name="mergeExec">the executor for those tasks, or null to use the merge's <c>MergeState.IntraMergeTaskExecutor</c></param>
    internal Lucene104ScalarQuantizedVectorsWriter(SegmentWriteState state, ScalarEncoding encoding, FlatVectorsWriter rawVectorDelegate, Lucene104ScalarQuantizedVectorScorer vectorsScorer, int numMergeWorkers, TaskExecutor mergeExec) : base(vectorsScorer)
    {
        this.numMergeWorkers = numMergeWorkers;
        this.mergeExec = mergeExec;
        this.vectorScorer = vectorsScorer;
        this.encoding = encoding;
        this.segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.MetaExtension);
        string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene104ScalarQuantizedVectorsFormat.VectorDataExtension);
        this.rawVectorDelegate = rawVectorDelegate;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context.Union(FileTypeHint.Data, FileDataHint.KnnVectors));
            CodecUtil.WriteIndexHeader(meta, Lucene104ScalarQuantizedVectorsFormat.MetaCodecName, Lucene104ScalarQuantizedVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorData, Lucene104ScalarQuantizedVectorsFormat.VectorDataCodecName, Lucene104ScalarQuantizedVectorsFormat.VersionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override IFlatFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        IFlatFieldVectorsWriter rawVectorDelegate = this.rawVectorDelegate.AddField(fieldInfo);
        if (fieldInfo.GetVectorEncoding().IsFloatingPoint())
        {
            IFieldWriter fieldWriter = IFieldWriter.Create(fieldInfo, rawVectorDelegate);
            fields.Add(fieldWriter);
            return fieldWriter;
        }

        return rawVectorDelegate;
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        rawVectorDelegate.Flush(maxDoc, sortMap);
        foreach (IFieldWriter field in fields)
        {
            float[] clusterCenter = field.ComputeCentroid();
            if (segmentWriteState.infoStream.IsEnabled(QuantizedVectorComponent))
            {
                segmentWriteState.infoStream.Message(QuantizedVectorComponent, "Vectors' count:" + field.GetVectors().Count);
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

    private void WriteField(IFieldWriter fieldData, float[] clusterCenter, int maxDoc, OptimizedScalarQuantizer quantizer)
    {
        // write vector values
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        WriteVectors(fieldData, clusterCenter, quantizer);
        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        float centroidDp = !fieldData.GetVectors().IsEmpty() ? VectorUtil.DotProduct(clusterCenter, clusterCenter) : 0;
        WriteMeta(fieldData.fieldInfo, maxDoc, vectorDataOffset, vectorDataLength, clusterCenter, centroidDp, fieldData.GetDocsWithFieldSet());
    }

    private void WriteVectors(IFieldWriter fieldData, float[] clusterCenter, OptimizedScalarQuantizer scalarQuantizer)
    {
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(fieldData.fieldInfo.GetVectorDimension())];
        byte[] vector = encoding switch
        {
            ScalarEncoding.UnsignedByte or ScalarEncoding.SevenBit => scratch,
            ScalarEncoding.PackedNibble or ScalarEncoding.SingleBitQueryNibble or ScalarEncoding.DibitQueryNibble => new byte[encoding.GetDocPackedLength(scratch.Length)]
        };
        for (int i = 0; i < fieldData.GetVectors().Count; i++)
        {
            OptimizedScalarQuantizer.QuantizationResult corrections = scalarQuantizer.ScalarQuantize(fieldData.FloatVectorValue(i), scratch, encoding.GetBits(), clusterCenter);
            PackIndexRecord(encoding, scratch, vector);

            vectorData.WriteBytes(vector, vector.Length);
            WriteCorrections(vectorData, corrections);
        }
    }

    private void WriteSortingField(IFieldWriter fieldData, float[] clusterCenter, int maxDoc, Lucene.Index.Sorter.DocMap sortMap, OptimizedScalarQuantizer scalarQuantizer)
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

    private void WriteSortedVectors(IFieldWriter fieldData, float[] clusterCenter, int[] ordMap, OptimizedScalarQuantizer scalarQuantizer)
    {
        byte[] scratch = new byte[encoding.GetDiscreteDimensions(fieldData.fieldInfo.GetVectorDimension())];
        byte[] vector = encoding switch
        {
            ScalarEncoding.UnsignedByte or ScalarEncoding.SevenBit => scratch,
            ScalarEncoding.PackedNibble or ScalarEncoding.SingleBitQueryNibble or ScalarEncoding.DibitQueryNibble => new byte[encoding.GetDocPackedLength(scratch.Length)]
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
            byte[] buffer = new byte[field.GetVectorDimension() * sizeof(float)];
            MemoryMarshal.AsBytes<float>(clusterCenter).CopyTo(buffer);
            meta.WriteBytes(buffer, buffer.Length);
            meta.WriteInt(FloatUtils.FloatToIntBits(centroidDp));
        }

        OrdToDocDISIReaderConfiguration.WriteStoredMeta(DirectMonotonicBlockShift, meta, vectorData, count, maxDoc, docsWithField);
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

    public override void MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeOneFlatVectorField(fieldInfo, mergeState, _ => false);
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// HNSW merges call this overload rather than <see cref="MergeOneFlatVectorField(FieldInfo, MergeState)"/>, so subclasses that customize merging must override this method too.
    /// </para>
    /// </summary>
    public override IMergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        return MergeOneFlatVectorField(fieldInfo, mergeState, needsMergeScorer);
    }

    private IMergeScorerData MergeOneFlatVectorField(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
    {
        // Don't need access to the random vectors, we can just use the merged
        rawVectorDelegate.MergeOneFlatVectorField(fieldInfo, mergeState);
        if (fieldInfo.GetVectorEncoding().IsFloatingPoint() == false)
        {
            return null;
        }

        // the merge workers, resolved once for the centroid and the records
        TaskExecutor executor = MergeExecutor(mergeState);
        float[] mergedCentroid = new float[fieldInfo.GetVectorDimension()];
        int vectorCount = MergeAndRecalculateCentroids(mergeState, fieldInfo, mergedCentroid, executor, numMergeWorkers);
        if (segmentWriteState.infoStream.IsEnabled(QuantizedVectorComponent))
        {
            segmentWriteState.infoStream.Message(QuantizedVectorComponent, "Vectors' count:" + vectorCount);
        }

        // Only asymmetric encodings have query-side records, and both FLOAT16 and FLOAT32 fields
        // score graphs with them.
        bool prepareQueryData = encoding.IsAsymmetric() && fieldInfo.GetVectorEncoding().IsFloatingPoint() && needsMergeScorer(vectorCount);
        long vectorDataOffset = vectorData.AlignFilePointer(sizeof(float));
        DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        IMergeScorerData mergeScorerData = WriteVectorAndQueryData(fieldInfo, mergeState, mergedCentroid, vectorCount, executor, numMergeWorkers, prepareQueryData, docsWithField);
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
        return segmentWriteState.context.WithHints(FileTypeHint.Data, FileDataHint.KnnVectors, DataAccessHint.Random);
    }

    /// <summary>
    /// Writes merged index-side records and, if <c>withQueries</c>, query-side records, in one pass.
    /// Index-side records go to the quantized vector data file, while query-side records go to a
    /// temporary file owned by the returned handle. Without query-side records, returns null.
    /// </summary>
    /// <param name="docsWithField">filled with the documents that were written</param>
    private IMergeScorerData WriteVectorAndQueryData(FieldInfo fieldInfo, MergeState mergeState, float[] centroid, int vectorCount, TaskExecutor executor, int numWorkers, bool withQueries, DocsWithFieldSet docsWithField)
    {
        IList<SourceIterator> sources = SourceSegments(fieldInfo, mergeState);
        // one task per worker, but no more tasks than chunks of vectors
        int numTasks = Math.Clamp(MathUtils.CeilDiv(vectorCount, MergedRecordWriter.ChunkSize), 1, numWorkers);
        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(fieldInfo.GetVectorSimilarityFunction());
        bool indexIsSorted = mergeState.needsIndexSort;
        int blockSize = Math.Clamp(vectorCount, 1, QuantizeBlockSize);
        MergedRecordWriter records = new MergedRecordWriter(executor, numTasks, sources, indexIsSorted, quantizer, encoding, centroid, blockSize);
        IndexOutput queryOut = null;
        if (withQueries)
        {
            queryOut = segmentWriteState.directory.CreateTempOutput(segmentWriteState.segmentInfo.name, "queries", QueryDataContext());
        }

        try
        {
            using (IndexOutput queryData = queryOut)
            {
                records.Write(vectorData, queryData, docsWithField);
                if (queryData != null)
                {
                    CodecUtil.WriteFooter(queryData);
                }
            }
        }
        catch (Exception t)
        {
            if (queryOut != null)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, segmentWriteState.directory, queryOut.GetName());
            }

            throw;
        }

        if (queryOut == null)
        {
            return null;
        }

        return new PreparedQueryData(segmentWriteState.directory, QueryDataContext(), fieldInfo, vectorScorer, queryOut.GetName());
    }

    /// <summary>
    /// Owns one field's temporary query-side records until its graph scorer takes them over.
    /// </summary>
    private sealed class PreparedQueryData : IMergeScorerData
    {
        private readonly Directory directory;
        private readonly IOContext context;
        private readonly FieldInfo fieldInfo;
        private readonly Lucene104ScalarQuantizedVectorScorer vectorScorer;
        private readonly string fileName;
        private bool spent;

        internal PreparedQueryData(Directory directory, IOContext context, FieldInfo fieldInfo, Lucene104ScalarQuantizedVectorScorer vectorScorer, string fileName)
        {
            this.directory = directory;
            this.context = context;
            this.fieldInfo = fieldInfo;
            this.vectorScorer = vectorScorer;
            this.fileName = fileName;
        }

        public ICloseableRandomVectorScorerSupplier ScorerSupplier(FlatVectorsReader mergedReader)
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

    /// <summary>
    /// Vectors in one block of merged records. Most of the memory this costs is the encoded records of
    /// two blocks: 5.5 MB each at 1024 dimensions with 1-bit codes and 4-bit queries.
    /// </summary>
    internal static readonly int QuantizeBlockSize = 8192;

    /// <summary>
    /// The executor that computes the centroid and quantizes a merged field. As for the HNSW graph
    /// merge, with more than one merge worker this is the format's executor if it has one and the
    /// merge's own otherwise; with one worker, or without either executor, tasks run on the merging
    /// thread.
    /// </summary>
    private TaskExecutor MergeExecutor(MergeState mergeState)
    {
        if (numMergeWorkers > 1)
        {
            if (mergeExec != null)
            {
                return mergeExec;
            }

            if (mergeState.intraMergeTaskExecutor != null)
            {
                return new TaskExecutor(mergeState.intraMergeTaskExecutor);
            }
        }

        return new TaskExecutor(WrapperUtils.Create((Runnable r) => r()));
    }

    /// <summary>
    /// The source segments of a merged field, each read as the quantizer reads it: inflated from fp16
    /// and normalized for COSINE. Segments without vectors are skipped, as their values cannot be
    /// copied.
    /// </summary>
    private static IList<SourceIterator> SourceSegments(FieldInfo fieldInfo, MergeState mergeState)
    {
        IList<SourceIterator> sources = new List<SourceIterator>();
        for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
        {
            KnnVectorsReader reader = mergeState.knnVectorsReaders[i];
            if (reader == null || HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name) == false)
            {
                continue;
            }

            FloatVectorValues values = FloatingPointVectorValues(reader, fieldInfo);
            if (values == null || values.Size() == 0)
            {
                continue;
            }

            if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
            {
                values = new NormalizedFloatVectorValues(values);
            }

            sources.Add(new SourceIterator(mergeState.docMaps[i], sources.Count, values));
        }

        return sources;
    }

    /// <summary>
    /// A source segment of a merge: its vectors, walked in merged order by a <see cref="DocIDMerger{T}"/>.
    /// </summary>
    internal sealed class SourceIterator : DocIDMerger<SourceIterator>.Sub
    {
        internal readonly int segment;
        internal readonly FloatVectorValues values;
        internal readonly KnnVectorValues.DocIndexIterator iterator;

        internal SourceIterator(MergeState.DocMap docMap, int segment, FloatVectorValues values) : base(docMap)
        {
            this.segment = segment;
            this.values = values;
            this.iterator = values.GetEnumerator();
        }

        public override int NextDoc()
        {
            return iterator.NextDoc();
        }
    }

    /// <summary>
    /// Bytes of the corrective terms that follow each record.
    /// </summary>
    private static readonly int CorrectionsLength = 3 * sizeof(float) + sizeof(int);

    /// <summary>
    /// <para>
    /// Writes the quantized records of a merged field in merged order, on one or more tasks. A <see cref="DocIDMerger{T}"/> over the source segments gives the merged order, and each task reads the source
    /// segments through its own copies of their values.
    /// </para>
    /// <para>
    /// For each block of up to <c>blockSize</c> merged documents:
    /// </para>
    /// <list type="number">
    /// <item><description>the merging thread takes the next documents from the merger and notes the source segment
    ///       and ordinal of each one's vector;</description></item>
    /// <item><description>the tasks claim chunks of the block and encode them into the block's byte arrays (see
    ///       <see cref="ParallelFor"/>);</description></item>
    /// <item><description>meanwhile the merging thread writes the previous block, with one call per file.</description></item>
    /// </list>
    /// <para>
    /// So two blocks are in use, about 21 MB each at 4096 dimensions with 1-bit codes and 4-bit
    /// queries. Each record goes to its fixed offset in its block, so the bytes do not depend on the
    /// number of tasks. Writes stay on the merging thread, because <c>OneMergeProgress#pauseNanos</c>
    /// expects the merge's rate limiter to pause that thread only.
    /// </para>
    /// </summary>
    internal sealed class MergedRecordWriter
    {
        /// <summary>
        /// Vectors that a task claims at a time within a block.
        /// </summary>
        internal static readonly int ChunkSize = 16;

        private readonly TaskExecutor executor;
        private readonly DocIDMerger<SourceIterator> merger;
        // [task][segment]: each task reads the source segments through its own copies
        private readonly FloatVectorValues[][] readers;
        private readonly OptimizedScalarQuantizer quantizer;
        private readonly ScalarEncoding encoding;
        private readonly float[] centroid;
        private readonly byte[] bits;
        private readonly int blockSize;
        private readonly int discreteDims;
        private readonly int indexPackedLength;
        private readonly int queryPackedLength;

        /// <summary>
        /// Reads <c>sources</c> on <c>numTasks</c> tasks of <c>executor</c>, in blocks of <c>blockSize</c> vectors, and quantizes them around <c>centroid</c>. A single task runs on the
        /// merging thread, so it reads the source values themselves instead of copies.
        /// </summary>
        internal MergedRecordWriter(TaskExecutor executor, int numTasks, IList<SourceIterator> sources, bool indexIsSorted, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, float[] centroid, int blockSize)
        {
            this.executor = executor;
            this.merger = DocIDMerger<SourceIterator>.Of(sources, indexIsSorted);
            this.readers = new FloatVectorValues[numTasks][];

            for (int row = 0; row < this.readers.Length; row++)
            {
                this.readers[row] = new FloatVectorValues[sources.Count];
            }

            for (int t = 0; t < numTasks; t++)
            {
                for (int s = 0; s < sources.Count; s++)
                {
                    FloatVectorValues values = sources[s].values;
                    readers[t][s] = numTasks == 1 ? values : values.Copy();
                }
            }

            this.quantizer = quantizer;
            this.encoding = encoding;
            this.centroid = centroid;
            this.bits = new byte[] { encoding.GetBits(), encoding.GetQueryBits() };
            this.blockSize = blockSize;
            this.discreteDims = encoding.GetDiscreteDimensions(centroid.Length);
            this.indexPackedLength = encoding switch
            {
                ScalarEncoding.UnsignedByte or ScalarEncoding.SevenBit => discreteDims,
                ScalarEncoding.PackedNibble or ScalarEncoding.SingleBitQueryNibble or ScalarEncoding.DibitQueryNibble => encoding.GetDocPackedLength(discreteDims)
            };
            this.queryPackedLength = encoding.GetQueryPackedLength(discreteDims);
        }

        /// <summary>
        /// Writes the index-side records to <c>vectorData</c> and, if <c>queryData</c> is not null,
        /// the query-side records to it, and adds the merged documents to <c>docsWithField</c>.
        /// </summary>
        internal void Write(IndexOutput vectorData, IndexOutput queryData, DocsWithFieldSet docsWithField)
        {
            int indexLength = indexPackedLength + CorrectionsLength;
            int queryLength = 0;
            if (queryData != null)
            {
                queryLength = queryPackedLength + CorrectionsLength;
            }

            Block encodingBlock = new Block(blockSize, indexLength, queryLength);
            Block writtenBlock = new Block(blockSize, indexLength, queryLength); // empty at first
            bool more;
            do
            {
                CollectNextDocs(encodingBlock);
                // a short block means the merger is exhausted; it must not be called again
                more = encodingBlock.count == blockSize;
                // effectively final copies for the lambdas
                Block toEncode = encodingBlock;
                Block toWrite = writtenBlock;
                IORangeConsumer encode = (task, from, to) => EncodeVectorAndQueryData(toEncode, readers[task], from, to);
                IORunnable writePrevious = () => WriteBlock(toWrite, vectorData, queryData, docsWithField);
                ParallelFor(executor, readers.Length, toEncode.count, ChunkSize, encode, writePrevious);
                encodingBlock = toWrite;
                writtenBlock = toEncode;
            }
            while (more);
            WriteBlock(writtenBlock, vectorData, queryData, docsWithField);
        }

        /// <summary>
        /// Quantizes vectors <c>from</c> to <c>to</c> of <c>block</c>, read through <c>segments</c>,
        /// and writes their records at their final offsets in the block.
        /// </summary>
        private void EncodeVectorAndQueryData(Block block, FloatVectorValues[] segments, int from, int to)
        {
            // scratch for this range: a few KB, small next to reading and quantizing its vectors
            float[] vector = new float[centroid.Length];
            byte[] indexQuantized = new byte[discreteDims];
            byte[] indexPacked = indexQuantized;
            if (indexPackedLength != discreteDims)
            {
                indexPacked = new byte[indexPackedLength];
            }

            byte[] queryQuantized = new byte[discreteDims];
            byte[] queryPacked = new byte[queryPackedLength];
            byte[][] destinations = new byte[][] { indexQuantized, queryQuantized };
            DataOutput index = new ByteArrayDataOutput(block.indexRecords, from * block.indexLength, (to - from) * block.indexLength);
            DataOutput query = null;
            if (block.queryLength > 0)
            {
                query = new ByteArrayDataOutput(block.queryRecords, from * block.queryLength, (to - from) * block.queryLength);
            }

            for (int i = from; i < to; i++)
            {
                // a copy, because the quantizer centers its input in place
                float[] source = segments[block.segments[i]].VectorValue(block.ords[i]);
                Array.Copy(source, 0, vector, 0, vector.Length);
                OptimizedScalarQuantizer.QuantizationResult indexCorrections;
                if (query == null)
                {
                    indexCorrections = quantizer.ScalarQuantize(vector, indexQuantized, encoding.GetBits(), centroid);
                }
                else
                {
                    // centers the vector once and quantizes it at both bit widths: index side, then query
                    OptimizedScalarQuantizer.QuantizationResult[] corrections = quantizer.MultiScalarQuantize(vector, destinations, bits, centroid);
                    indexCorrections = corrections[0];
                    WriteQueryRecord(query, queryQuantized, queryPacked, corrections[1]);
                }

                PackIndexRecord(encoding, indexQuantized, indexPacked);
                index.WriteBytes(indexPacked, indexPacked.Length);
                WriteCorrections(index, indexCorrections);
            }
        }

        private void CollectNextDocs(Block block)
        {
            int count = 0;
            for (SourceIterator sub; count < blockSize && (sub = merger.Next()) != null; count++)
            {
                block.docs[count] = sub.mappedDocID;
                block.segments[count] = sub.segment;
                block.ords[count] = sub.iterator.Index();
            }

            block.count = count;
        }

        private void WriteBlock(Block block, IndexOutput vectorData, IndexOutput queryData, DocsWithFieldSet docsWithField)
        {
            vectorData.WriteBytes(block.indexRecords, block.count * block.indexLength);
            if (queryData != null)
            {
                queryData.WriteBytes(block.queryRecords, block.count * block.queryLength);
            }

            for (int i = 0; i < block.count; i++)
            {
                docsWithField.Add(block.docs[i]);
            }
        }
    }

    /// <summary>
    /// One block of merged vectors: for each, its merged doc, source segment and ordinal in it.
    /// </summary>
    internal sealed class Block
    {
        internal readonly int[] docs;
        internal readonly int[] segments;
        internal readonly int[] ords;
        // the encoded records; queryLength is 0 without query-side records
        internal readonly int indexLength;
        internal readonly int queryLength;
        internal readonly byte[] indexRecords;
        internal readonly byte[] queryRecords;
        internal int count;

        internal Block(int size, int indexLength, int queryLength)
        {
            this.indexLength = indexLength;
            this.queryLength = queryLength;
            docs = new int[size];
            segments = new int[size];
            ords = new int[size];
            indexRecords = new byte[size * indexLength];
            queryRecords = new byte[size * queryLength];
        }
    }

    /// <summary>
    /// Like <c>IOConsumer</c>, for items <c>from</c> to <c>to</c> processed by task <c>task</c>.
    /// </summary>
    internal delegate void IORangeConsumer(int task, int from, int to);

    /// <summary>
    /// <para>
    /// A parallel for-loop: runs <c>body</c> over items 0 to <c>count</c> on up to <c>numTasks</c>
    /// tasks of <c>executor</c>. Each task claims the next <c>chunkSize</c> items until none are
    /// left, so a slow task does not hold up the others. Task <c>t</c> always calls <c>body</c> with
    /// <c>task == t</c>, so a body can keep state per task.
    /// </para>
    /// <para>
    /// If <c>onMergingThread</c> is not null, it runs once on the calling thread while the tasks
    /// run: the task that runs on the calling thread runs it first (<c>TaskExecutor.InvokeAll</c>
    /// always runs at least one task on the calling thread), and if none did, it runs after them.
    /// </para>
    /// </summary>
    internal static void ParallelFor(TaskExecutor executor, int numTasks, int count, int chunkSize, IORangeConsumer body, IORunnable onMergingThread)
    {
        Thread callingThread = Thread.CurrentThread;
        AtomicBoolean hookDone = new AtomicBoolean(onMergingThread == null);
        AtomicInt32 nextChunk = new AtomicInt32();
        int tasksToRun = Math.Clamp(MathUtils.CeilDiv(count, chunkSize), 1, numTasks);
        IList<Callable<JavaVoid>> tasks = new List<Callable<JavaVoid>>(tasksToRun);
        for (int t = 0; t < tasksToRun; t++)
        {
            int task = t;
            tasks.Add(() =>
            {
                if (Thread.CurrentThread == callingThread && hookDone.CompareAndSet(false, true))
                {
                    onMergingThread();
                }

                for (int from = nextChunk.GetAndAdd(chunkSize); from < count; from = nextChunk.GetAndAdd(chunkSize))
                {
                    body(task, from, Math.Min(count, from + chunkSize));
                }

                return null;
            });
        }

        executor.InvokeAll(tasks);
        if (hookDone.CompareAndSet(false, true))
        {
            onMergingThread();
        }
    }

    /// <summary>
    /// Packs a quantized index-side record from <c>scratch</c> into <c>dest</c>. <c>ScalarEncoding.UnsignedByte</c> and <c>ScalarEncoding.SevenBit</c> write the quantized bytes as
    /// they are, so for them this is a copy, and callers that pass the same array for both save it.
    /// </summary>
    internal static void PackIndexRecord(ScalarEncoding encoding, byte[] scratch, byte[] dest)
    {
        switch (encoding)
        {
            case ScalarEncoding.PackedNibble:
                OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, dest);
                break;
            case ScalarEncoding.SingleBitQueryNibble:
                OptimizedScalarQuantizer.PackAsBinary(scratch, dest);
                break;
            case ScalarEncoding.DibitQueryNibble:
                OptimizedScalarQuantizer.TransposeDibit(scratch, dest);
                break;
            case ScalarEncoding.UnsignedByte:
            case ScalarEncoding.SevenBit:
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
            case VectorEncoding.Float32:
                return reader.GetFloatVectorValues(fieldInfo.name);
            case VectorEncoding.Float16:
                Float16VectorValues f16 = reader.GetFloat16VectorValues(fieldInfo.name);
                return f16 == null ? null : new Float16AsFloatVectorValues(f16);
            default:
                return null;
        }
    }

    /// <summary>
    /// Computes the centroid of the merged vectors into <c>mergedCentroid</c> and returns their
    /// count. Recomputing it reads every vector, on up to <c>workers</c> tasks of <c>executor</c>;
    /// with one worker, pass an executor that runs tasks on the calling thread.
    /// </summary>
    internal static int MergeAndRecalculateCentroids(MergeState mergeState, FieldInfo fieldInfo, float[] mergedCentroid, TaskExecutor executor, int workers)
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
            return CalculateCentroid(mergeState, fieldInfo, mergedCentroid, executor, workers);
        }
        else
        {
            for (int j = 0; j < mergedCentroid.Length; j++)
            {
                mergedCentroid[j] = mergedCentroid[j] / totalVectorCount;
            }

            if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
            {
                VectorUtil.L2normalize(mergedCentroid);
            }

            return totalVectorCount;
        }
    }

    /// <summary>
    /// Live vectors that one task sums when a merge recomputes the centroid. Fixed, so that the
    /// centroid does not depend on the number of workers.
    /// </summary>
    internal static readonly int CentroidChunkSize = 1024;

    internal static int CalculateCentroid(MergeState mergeState, FieldInfo fieldInfo, float[] centroid, TaskExecutor executor, int workers)
    {
        if (Asserts.Enabled && !fieldInfo.GetVectorEncoding().IsFloatingPoint())
            throw new InvalidOperationException("fieldInfo.GetVectorEncoding().IsFloatingPoint()");
        // clear out the centroid
        Arrays.Fill(centroid, 0);
        double[] sums = new double[centroid.Length];
        int count = 0;
        for (int i = 0; i < mergeState.knnVectorsReaders.Length; i++)
        {
            KnnVectorsReader knnVectorsReader = mergeState.knnVectorsReaders[i];
            if (knnVectorsReader == null || !HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
            {
                continue;
            }

            count += AccumulateCentroid(knnVectorsReader, fieldInfo, mergeState.liveDocs[i], sums, executor, workers);
        }

        if (count == 0)
        {
            return count;
        }

        for (int i = 0; i < centroid.Length; i++)
        {
            centroid[i] = (float)(sums[i] / count);
        }

        if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
        {
            VectorUtil.L2normalize(centroid);
        }

        return count;
    }

    private static int AccumulateCentroid(KnnVectorsReader reader, FieldInfo fieldInfo, IBits liveDocs, double[] sums, TaskExecutor executor, int workers)
    {
        FloatVectorValues vectorValues = FloatingPointVectorValues(reader, fieldInfo);
        if (vectorValues == null)
        {
            return 0;
        }

        return SumVectors(vectorValues, liveDocs, sums, executor, workers);
    }

    /// <summary>
    /// Adds the live vectors of <c>values</c> to <c>sums</c> and returns how many there are. The
    /// merging thread collects the ordinals of up to <c>numWorkers</c> chunks of <see cref="CentroidChunkSize"/> live vectors at a time, the tasks each sum one chunk in doubles (see
    /// <see cref="ParallelFor"/>), and the merging thread adds the chunk sums in chunk order. So the result
    /// does not depend on the number of workers.
    /// </summary>
    internal static int SumVectors(FloatVectorValues values, IBits liveDocs, double[] sums, TaskExecutor executor, int numWorkers)
    {
        int numTasks = Math.Clamp(MathUtils.CeilDiv(values.Size(), CentroidChunkSize), 1, numWorkers);
        // each task reads through its own copy; a single task runs on the merging thread
        FloatVectorValues[] readers = new FloatVectorValues[numTasks];
        for (int t = 0; t < numTasks; t++)
        {
            readers[t] = numTasks == 1 ? values : values.Copy();
        }

        int[] ords = new int[numTasks * CentroidChunkSize];
        double[][] chunkSums = new double[numTasks][];

        for (int row1 = 0; row1 < chunkSums.Length; row1++)
        {
            chunkSums[row1] = new double[sums.Length];
        }

        KnnVectorValues.DocIndexIterator iterator = values.GetEnumerator();

        int count = 0;
        int live;
        do
        {
            live = NextLiveOrds(iterator, liveDocs, ords);
            IORangeConsumer sumChunk = (task, from, to) =>
            {
                if (Asserts.Enabled && !(from % CentroidChunkSize == 0 && to - from <= CentroidChunkSize))
                    throw new InvalidOperationException("from%CENTROID_CHUNK_SIZE==0&&to-from<=CENTROID_CHUNK_SIZE");
                double[] chunkSum = chunkSums[from / CentroidChunkSize];
                Arrays.Fill(chunkSum, 0);
                for (int i = from; i < to; i++)
                {
                    float[] vector = readers[task].VectorValue(ords[i]);
                    for (int d = 0; d < vector.Length; d++)
                    {
                        chunkSum[d] += vector[d];
                    }
                }
            };
            ParallelFor(executor, numTasks, live, CentroidChunkSize, sumChunk, null);
            for (int c = 0; c < MathUtils.CeilDiv(live, CentroidChunkSize); c++)
            {
                for (int d = 0; d < sums.Length; d++)
                {
                    sums[d] += chunkSums[c][d];
                }
            }

            count += live;
        }
        while (live == ords.Length);
        return count;
    }

    /// <summary>
    /// Fills <c>ords</c> with the ordinals of the next live vectors of <c>iterator</c>, and returns
    /// how many it found; fewer than <c>ords.length</c> means the iterator is exhausted.
    /// </summary>
    private static int NextLiveOrds(KnnVectorValues.DocIndexIterator iterator, IBits liveDocs, int[] ords)
    {
        int count = 0;
        while (count < ords.Length)
        {
            int doc = iterator.NextDoc();
            if (doc == NoMoreDocs)
            {
                break;
            }

            if (liveDocs == null || liveDocs.Get(doc))
            {
                ords[count++] = iterator.Index();
            }
        }

        return count;
    }

    public override long RamBytesUsed()
    {
        long total = ShallowRamBytesUsed;
        // The rawVectorDelegate tracks all vector data for both byte and float32 fields.
        // For byte vector fields (which bypass our FieldWriter), this is the only accounting.
        // For float32 fields, this covers the flat vector data; our FieldWriter adds the
        // quantization-specific overhead (magnitudes, dimensionSums) on top.
        total += rawVectorDelegate.RamBytesUsed();
        foreach (IFieldWriter field in fields)
        {
            // quantizationOverheadBytesUsed() intentionally excludes flatFieldVectorsWriter
            // because rawVectorDelegate.ramBytesUsed() already accounts for all flat vector
            // data at the writer level. Calling field.ramBytesUsed() here would double-count.
            total += field.QuantizationOverheadBytesUsed();
        }

        return total;
    }

    // Java's FieldWriter<?>
    internal interface IFieldWriter : IFlatFieldVectorsWriter
    {
        FieldInfo fieldInfo { get; }
        /// <summary>
        /// The ordinal's stored vector as fp32, ready for quantization. Scaled to unit length for
        /// COSINE. DotProduct vectors are expected to already be unit length.
        /// </summary>
        float[] FloatVectorValue(int ord);
        /// <summary>
        /// Returns the mean of the accumulated vectors, unit-length for COSINE, used as the quantization
        /// centroid. All zeroes when no vectors were added.
        /// </summary>
        float[] ComputeCentroid();
        /// <summary>
        /// Returns the RAM usage of quantization-specific state only (magnitudes, dimensionSums, shallow
        /// object overhead). The underlying flat vector data is tracked separately by the
        /// rawVectorDelegate at the writer level to avoid double-counting.
        /// </summary>
        long QuantizationOverheadBytesUsed();

        static IFieldWriter Create(FieldInfo fieldInfo, IFlatFieldVectorsWriter flatFieldVectorsWriter)
        {
            return fieldInfo.GetVectorEncoding() switch
            {
                VectorEncoding.Byte => throw new NotSupportedException("Byte Vectors aren't supported"),
                VectorEncoding.Float32 => new Float32FieldWriter(fieldInfo, (FlatFieldVectorsWriter<float[]>)flatFieldVectorsWriter),
                VectorEncoding.Float16 => new Float16FieldWriter(fieldInfo, (FlatFieldVectorsWriter<short[]>)flatFieldVectorsWriter)
            };
        }
    }

    internal abstract class FieldWriter<T> : FlatFieldVectorsWriter<T>, IFieldWriter
        where T : class
    {
        private static readonly long ShallowSize = ShallowSizeOfInstance(typeof(FieldWriter<T>));
        protected readonly FieldInfo fieldInfo;
        FieldInfo IFieldWriter.fieldInfo => fieldInfo;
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

            if (Asserts.Enabled && !flatFieldVectorsWriter.IsFinished())
                throw new InvalidOperationException("flatFieldVectorsWriter.IsFinished()");
            finished = true;
        }

        public override bool IsFinished()
        {
            return finished && flatFieldVectorsWriter.IsFinished();
        }

        /// <summary>
        /// The ordinal's stored vector as fp32, ready for quantization. Scaled to unit length for
        /// COSINE. DotProduct vectors are expected to already be unit length.
        /// </summary>
        public abstract float[] FloatVectorValue(int ord);

        /// <summary>
        /// Adds <c>vector</c> to the centroid sums, unit-scaled when COSINE, and caches its magnitude
        /// for <see cref="ScaleToUnitLength"/>.
        /// </summary>
        protected void AccumulateFloats(float[] vector)
        {
            if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
            {
                float dp = VectorUtil.DotProduct(vector, vector);
                float divisor = (float)Math.Sqrt(dp);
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

                if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
                {
                    VectorUtil.L2normalize(centroid);
                }
            }

            return centroid;
        }

        /// <summary>
        /// Writes <c>src</c> into <c>dst</c> scaled to unit length, using the magnitude cached for
        /// <c>ord</c>. The two arrays may be the same.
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
            long size = ShallowSize;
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
            if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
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
            if (fieldInfo.GetVectorSimilarityFunction() == VectorSimilarityFunction.Cosine)
            {
                ScaleToUnitLength(inflated, inflated, ord);
            }

            return inflated;
        }

        /// <summary>
        /// Inflates an fp16 vector into <c>Inflated</c>.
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

    /// <summary>
    /// Exposes a <see cref="Float16VectorValues"/> as <see cref="FloatVectorValues"/>, inflating fp16 to fp32 on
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
