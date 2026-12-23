using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Packed;
using Lucene.Util.Quantization;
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

namespace Lucene.Codecs.Lucene99;
public sealed class Lucene99HnswVectorsReader : KnnVectorsReader, QuantizedVectorsReader, HnswGraphProvider
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99HnswVectorsFormat));
    // Number of ordinals to score at a time when scoring exhaustively rather than using HNSW.
    public static readonly int EXHAUSTIVE_BULK_SCORE_ORDS = 64;
    private readonly FlatVectorsReader flatVectorsReader;
    private readonly FieldInfos fieldInfos;
    private readonly IntObjectHashMap<FieldEntry> fields;
    private readonly IndexInput vectorIndex;
    private readonly int version;
    public Lucene99HnswVectorsReader(SegmentReadState state, FlatVectorsReader flatVectorsReader)
    {
        this.fields = new IntObjectHashMap<FieldEntry>();
        this.flatVectorsReader = flatVectorsReader;
        this.fieldInfos = state.fieldInfos;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.META_EXTENSION);
        int versionMeta = -1;
        try
        {
            using (Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
            {
                Exception priorE = null;
                try
                {
                    versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene99HnswVectorsFormat.META_CODEC_NAME, Lucene99HnswVectorsFormat.VERSION_START, Lucene99HnswVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                    ReadFields(meta);
                }
                catch (Exception exception)
                {
                    priorE = exception;
                }
                finally
                {
                    CodecUtil.CheckFooter(meta, priorE);
                }

                this.version = versionMeta;
                this.vectorIndex = OpenDataInput(state, versionMeta, Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION, Lucene99HnswVectorsFormat.VECTOR_INDEX_CODEC_NAME, state.context.WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.RANDOM, PreloadHint.INSTANCE));
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    private Lucene99HnswVectorsReader(Lucene99HnswVectorsReader reader, FlatVectorsReader flatVectorsReader)
    {
        this.flatVectorsReader = flatVectorsReader;
        this.fieldInfos = reader.fieldInfos;
        this.fields = reader.fields;
        this.vectorIndex = reader.vectorIndex;
        this.version = reader.version;
    }

    public override KnnVectorsReader GetMergeInstance()
    {
        return new Lucene99HnswVectorsReader(this, this.flatVectorsReader.GetMergeInstance());
    }

    public override void FinishMerge()
    {
        flatVectorsReader.FinishMerge();
    }

    public FlatVectorsReader GetFlatVectorsReader()
    {
        return flatVectorsReader;
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, fileExtension);
        IndexInput @in = state.directory.OpenInput(fileName, context);
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99HnswVectorsFormat.VERSION_START, Lucene99HnswVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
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

    private void ReadFields(Lucene.Store.ChecksumIndexInput meta)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = fieldInfos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = ReadField(meta, info);
            ValidateFieldEntry(info, fieldEntry);
            fields.Put(info.number, fieldEntry);
        }
    }

    private void ValidateFieldEntry(FieldInfo info, FieldEntry fieldEntry)
    {
        int dimension = info.GetVectorDimension();
        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + dimension + " != " + fieldEntry.dimension);
        }
    }

    // List of vector similarity functions. This list is defined here, in order
    // to avoid an undesirable dependency on the declaration and order of values
    // in VectorSimilarityFunction. The list values and order must be identical
    // to that of {@link o.a.l.c.l.Lucene94FieldInfosFormat#SIMILARITY_FUNCTIONS}.
    public static readonly IList<VectorSimilarityFunction> SIMILARITY_FUNCTIONS = ListUtils.Of(VectorSimilarityFunction.EUCLIDEAN, VectorSimilarityFunction.DOT_PRODUCT, VectorSimilarityFunction.COSINE, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
    public static VectorSimilarityFunction ReadSimilarityFunction(Lucene.Store.DataInput input)
    {
        int i = input.ReadInt();
        if (i < 0 || i >= SIMILARITY_FUNCTIONS.Count)
        {
            throw new ArgumentException("invalid distance function: " + i);
        }

        return SIMILARITY_FUNCTIONS[i];
    }

    public static VectorEncoding ReadVectorEncoding(Lucene.Store.DataInput input)
    {
        int encodingId = input.ReadInt();
        var values = Enum.GetValues<VectorEncoding>();
        if (encodingId < 0 || encodingId >= values.Length)
        {
            throw new Lucene.Index.CorruptIndexException("Invalid vector encoding id: " + encodingId, input);
        }

        return values[encodingId];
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

    public long RamBytesUsed()
    {
        return Lucene99HnswVectorsReader.SHALLOW_SIZE + fields.RamBytesUsed() + flatVectorsReader.RamBytesUsed();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        flatVectorsReader.CheckIntegrity(merge);
        CodecUtil.ChecksumEntireFile(vectorIndex, merge);
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return flatVectorsReader.GetFloatVectorValues(field);
    }

    public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return flatVectorsReader.GetFloatVectorValues(field, access);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        return flatVectorsReader.GetByteVectorValues(field);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        return flatVectorsReader.GetFloat16VectorValues(field);
    }

    private FieldEntry GetFieldEntryOrThrow(string field)
    {
        FieldInfo info = fieldInfos.FieldInfo(field);
        FieldEntry entry;
        if (info == null || (entry = fields[info.number]) == null)
        {
            throw new ArgumentException("field=\"" + field + "\" not found");
        }

        return entry;
    }

    private FieldEntry GetFieldEntry(string field, VectorEncoding expectedEncoding)
    {
        FieldEntry fieldEntry = GetFieldEntryOrThrow(field);
        if (fieldEntry.vectorEncoding != expectedEncoding)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fieldEntry.vectorEncoding + " expected: " + expectedEncoding);
        }

        return fieldEntry;
    }

    public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT32);
        Search(fieldEntry, knnCollector, acceptDocs, (() => flatVectorsReader.GetRandomVectorScorer(field, target)));
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.BYTE);
        Search(fieldEntry, knnCollector, acceptDocs, () => flatVectorsReader.GetRandomVectorScorer(field, target));
    }

    public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        FieldEntry fieldEntry = GetFieldEntry(field, VectorEncoding.FLOAT16);
        Search(fieldEntry, knnCollector, acceptDocs, (() => flatVectorsReader.GetRandomVectorScorer(field, target)));
    }

    private void Search(FieldEntry fieldEntry, KnnCollector knnCollector, AcceptDocs acceptDocs, IOSupplier<RandomVectorScorer> scorerSupplier)
    {
        if (fieldEntry.size == 0 || knnCollector.K() == 0)
        {
            return;
        }

        RandomVectorScorer scorer = scorerSupplier();
        KnnCollector collector = new OrdinalTranslatedKnnCollector(knnCollector, scorer.OrdToDoc);
        // Take into account if quantized? E.g. some scorer cost?
        // Use approximate cardinality as this is good enough, but ensure we don't exceed the graph
        // size as that is illogical
        int graphSize = (fieldEntry.vectorIndexLength == 0) ? 0 : fieldEntry.size;
        int filteredDocCount = Math.Min(acceptDocs.Cost(), graphSize);
        Bits accepted = acceptDocs.Bits();
        Bits acceptedOrds = scorer.GetAcceptOrds(accepted);
        int numVectors = scorer.MaxOrd();
        bool doHnsw = knnCollector.K() < numVectors;
        // The approximate number of vectors that would be visited if we did not filter
        int unfilteredVisit = HnswGraphSearcher.ExpectedVisitedNodes(knnCollector.K(), graphSize);
        if (unfilteredVisit >= filteredDocCount || graphSize == 0)
        {
            doHnsw = false;
        }

        if (doHnsw)
        {
            HnswGraphSearcher.Search(scorer, collector, GetGraph(fieldEntry), acceptedOrds, filteredDocCount);
        }
        else
        {
            // if k is larger than the number of vectors we expect to visit in an HNSW search,
            // we can just iterate over all vectors and collect them.
            int[] ords = new int[EXHAUSTIVE_BULK_SCORE_ORDS];
            float[] scores = new float[EXHAUSTIVE_BULK_SCORE_ORDS];
            int numOrds = 0;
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
    }

    public HnswGraph GetGraph(string field)
    {
        FieldInfo info = fieldInfos.FieldInfo(field);
        FieldEntry entry;
        if (info == null || (entry = fields[info.number]) == null)
        {
            throw new ArgumentException("field=\"" + field + "\" not found");
        }

        if (entry.vectorIndexLength > 0)
        {
            return GetGraph(entry);
        }
        else
        {
            return HnswGraph.EMPTY;
        }
    }

    private HnswGraph GetGraph(FieldEntry entry)
    {
        if (entry.vectorIndexLength == 0)
        {
            return HnswGraph.EMPTY;
        }

        return new OffHeapHnswGraph(entry, vectorIndex, this);
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        FieldEntry entry = GetFieldEntryOrThrow(fieldInfo.name);
        var flat = flatVectorsReader.GetOffHeapByteSize(fieldInfo);
        var graph = Map.Of(Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION, entry.vectorIndexLength);
        return KnnVectorsReader.MergeOffHeapByteSizeMaps(flat, graph);
    }

    public override int GetVectorCount(FieldInfo fieldInfo)
    {
        return GetFieldEntryOrThrow(fieldInfo.name).size;
    }

    public override void Dispose()
    {
        IOUtils.Dispose(flatVectorsReader, vectorIndex);
    }

    public BaseQuantizedByteVectorValues GetQuantizedVectorValues(string field)
    {
        if (flatVectorsReader is QuantizedVectorsReader qvr)
        {
            return qvr.GetQuantizedVectorValues(field);
        }

        return null;
    }

    public ScalarQuantizer GetQuantizationState(string field)
    {
        if (flatVectorsReader is QuantizedVectorsReader qvr)
        {
            return qvr.GetQuantizationState(field);
        }

        return null;
    }

    public CloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState)
    {
        if (flatVectorsReader is QuantizedVectorsReader qvr)
        {
            return qvr.GetRandomVectorScorerSupplierForMerge(fieldInfo, segmentWriteState);
        }

        return null;
    }

    private record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, long vectorIndexOffset, long vectorIndexLength, int M, int numLevels, int dimension, int size, int[][] nodesByLevel, DirectMonotonicReader.Meta offsetsMeta, long offsetsOffset, int offsetsBlockShift, long offsetsLength)
    {
        internal static FieldEntry Create(IndexInput input, VectorEncoding vectorEncoding, VectorSimilarityFunction similarityFunction)
        {
            var vectorIndexOffset = input.ReadVLong();
            var vectorIndexLength = input.ReadVLong();
            var dimension = input.ReadVInt();
            var size = input.ReadInt();
            // read nodes by level
            var M = input.ReadVInt();
            var numLevels = input.ReadVInt();
            var nodesByLevel = new int[numLevels][];
            long numberOfOffsets = 0;
            long offsetsOffset;
            int offsetsBlockShift;
            DirectMonotonicReader.Meta offsetsMeta;
            long offsetsLength;
            for (int level = 0; level < numLevels; level++)
            {
                if (level > 0)
                {
                    int numNodesOnLevel = input.ReadVInt();
                    numberOfOffsets += numNodesOnLevel;
                    nodesByLevel[level] = new int[numNodesOnLevel];
                    nodesByLevel[level][0] = input.ReadVInt();
                    for (int i = 1; i < numNodesOnLevel; i++)
                    {
                        nodesByLevel[level][i] = nodesByLevel[level][i - 1] + input.ReadVInt();
                    }
                }
                else
                {
                    numberOfOffsets += size;
                }
            }

            if (numberOfOffsets > 0)
            {
                offsetsOffset = input.ReadLong();
                offsetsBlockShift = input.ReadVInt();
                offsetsMeta = DirectMonotonicReader.LoadMeta(input, numberOfOffsets, offsetsBlockShift);
                offsetsLength = input.ReadLong();
            }
            else
            {
                offsetsOffset = 0;
                offsetsBlockShift = 0;
                offsetsMeta = null;
                offsetsLength = 0;
            }

            return new FieldEntry(similarityFunction, vectorEncoding, vectorIndexOffset, vectorIndexLength, M, numLevels, dimension, size, nodesByLevel, offsetsMeta, offsetsOffset, offsetsBlockShift, offsetsLength);
        }
    }

    /// <summary>
    /// Read the nearest-neighbors graph from the index input
    /// </summary>
    private sealed class OffHeapHnswGraph : HnswGraph
    {
        internal readonly IndexInput dataIn;
        internal readonly int[][] nodesByLevel;
        internal readonly int numLevels;
        internal readonly int entryNode;
        internal readonly int size;
        internal int arcCount;
        internal int arcUpTo;
        internal int arc;
        private readonly int maxConn;
        private readonly DirectMonotonicReader graphLevelNodeOffsets;
        private readonly long[] graphLevelNodeIndexOffsets;
        // Allocated to be M*2 to track the current neighbors being explored
        private readonly int[] currentNeighborsBuffer;
        internal OffHeapHnswGraph(FieldEntry entry, IndexInput vectorIndex, Lucene99HnswVectorsReader pclass)
        {
            this.pclass = pclass;
            this.dataIn = vectorIndex.Slice("graph-data", entry.vectorIndexOffset, entry.vectorIndexLength);
            this.nodesByLevel = entry.nodesByLevel;
            this.numLevels = entry.numLevels;
            this.entryNode = numLevels > 1 ? nodesByLevel[numLevels - 1][0] : 0;
            this.size = entry.size;
            RandomAccessInput addressesData = vectorIndex.RandomAccessSlice(entry.offsetsOffset, entry.offsetsLength);
            this.graphLevelNodeOffsets = DirectMonotonicReader.GetInstance(entry.offsetsMeta, addressesData);
            this.currentNeighborsBuffer = new int[entry.M * 2];
            this.maxConn = entry.M;
            graphLevelNodeIndexOffsets = new long[numLevels];
            graphLevelNodeIndexOffsets[0] = 0;
            for (int i = 1; i < numLevels; i++)
            {
                // nodesByLevel is `null` for the zeroth level as we know its size
                int nodeCount = nodesByLevel[i - 1] == null ? size : nodesByLevel[i - 1].Length;
                graphLevelNodeIndexOffsets[i] = graphLevelNodeIndexOffsets[i - 1] + nodeCount;
            }
        }

        public override void Seek(int level, int targetOrd)
        {
            int targetIndex = level == 0 ? targetOrd : DummyArrays.BinarySearch(nodesByLevel[level], 0, nodesByLevel[level].Length, targetOrd);
            if (Asserts.Enabled && !(targetIndex >= 0))
                throw new InvalidOperationException("seek level=" + level + " target=" + targetOrd + " not found: " + targetIndex);
            // unsafe; no bounds checking
            dataIn.Seek(graphLevelNodeOffsets[targetIndex + graphLevelNodeIndexOffsets[level]]);
            arcCount = dataIn.ReadVInt();
            if (Asserts.Enabled && !(arcCount <= currentNeighborsBuffer.Length))
                throw new InvalidOperationException("too many neighbors: " + arcCount);
            if (arcCount > 0)
            {
                int sum = 0;
                if (this.pclass.version >= VERSION_GROUPVARINT)
                {
                    GroupVIntUtil.ReadGroupVInts(dataIn, currentNeighborsBuffer, arcCount);
                    for (int i = 0; i < arcCount; i++)
                    {
                        sum += currentNeighborsBuffer[i];
                        currentNeighborsBuffer[i] = sum;
                    }
                }
                else
                {
                    for (int i = 0; i < arcCount; i++)
                    {
                        sum += dataIn.ReadVInt();
                        currentNeighborsBuffer[i] = sum;
                    }
                }
            }

            arc = -1;
            arcUpTo = 0;
        }

        public override int Size()
        {
            return size;
        }

        public override int NextNeighbor()
        {
            if (arcUpTo >= arcCount)
            {
                return NO_MORE_DOCS;
            }

            arc = currentNeighborsBuffer[arcUpTo];
            ++arcUpTo;
            return arc;
        }

        public override int NeighborCount()
        {
            return arcCount;
        }

        public override int NumLevels()
        {
            return numLevels;
        }

        public override int MaxConn()
        {
            return maxConn;
        }

        public override int EntryNode()
        {
            return entryNode;
        }

        public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            if (level == 0)
            {
                return new DenseNodesIterator(Size());
            }
            else
            {
                return new ArrayNodesIterator(nodesByLevel[level]);
            }
        }

        private readonly Lucene99HnswVectorsReader pclass;
    }
}
