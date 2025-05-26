using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Packed;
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
public sealed class Lucene99HnswVectorsReader : KnnVectorsReader, QuantizedVectorsReader, HnswGraphProvider
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99HnswVectorsFormat));
    private readonly FlatVectorsReader flatVectorsReader;
    private readonly FieldInfos fieldInfos;
    private readonly Dictionary<string, FieldEntry> fields = new Dictionary();
    private readonly IndexInput vectorIndex;
    public Lucene99HnswVectorsReader(SegmentReadState state, FlatVectorsReader flatVectorsReader)
    {
        this.flatVectorsReader = flatVectorsReader;
        bool success = false;
        this.fieldInfos = state.fieldInfos;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.META_EXTENSION);
        int versionMeta = -1;
        try
        {
            using (Org.Apache.Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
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

                this.vectorIndex = OpenDataInput(state, versionMeta, Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION, Lucene99HnswVectorsFormat.VECTOR_INDEX_CODEC_NAME, state.context.WithReadAdvice(ReadAdvice.RANDOM));
                success = true;
            }
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, Org.Apache.Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, fileExtension);
        IndexInput @in = state.directory.OpenInput(fileName, context);
        bool success = false;
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99HnswVectorsFormat.VERSION_START, Lucene99HnswVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (versionMeta != versionVectorData)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + versionMeta + ", " + codecName + "=" + versionVectorData, @in);
            }

            CodecUtil.RetrieveChecksum(@in);
            success = true;
            return @in;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(@in);
            }
        }
    }

    private void ReadFields(Org.Apache.Lucene.Store.ChecksumIndexInput meta)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = fieldInfos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = ReadField(meta, info);
            ValidateFieldEntry(info, fieldEntry);
            fields.Put(info.name, fieldEntry);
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
    public static readonly IList<VectorSimilarityFunction> SIMILARITY_FUNCTIONS = List.Of(VectorSimilarityFunction.EUCLIDEAN, VectorSimilarityFunction.DOT_PRODUCT, VectorSimilarityFunction.COSINE, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
    public static VectorSimilarityFunction ReadSimilarityFunction(Org.Apache.Lucene.Store.DataInput input)
    {
        int i = input.ReadInt();
        if (i < 0 || i >= SIMILARITY_FUNCTIONS.Count)
        {
            throw new ArgumentException("invalid distance function: " + i);
        }

        return SIMILARITY_FUNCTIONS[i];
    }

    public static VectorEncoding ReadVectorEncoding(Org.Apache.Lucene.Store.DataInput input)
    {
        int encodingId = input.ReadInt();
        if (encodingId < 0 || encodingId >= VectorEncoding.Values().length)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid vector encoding id: " + encodingId, input);
        }

        return VectorEncoding.Values()[encodingId];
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
        return Lucene99HnswVectorsReader.SHALLOW_SIZE + RamUsageEstimator.SizeOfMap(fields, RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldEntry))) + flatVectorsReader.RamBytesUsed();
    }

    public override void CheckIntegrity()
    {
        flatVectorsReader.CheckIntegrity();
        CodecUtil.ChecksumEntireFile(vectorIndex);
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return flatVectorsReader.GetFloatVectorValues(field);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        return flatVectorsReader.GetByteVectorValues(field);
    }

    public override void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        Search(fields[field], knnCollector, acceptDocs, VectorEncoding.FLOAT32, (() => flatVectorsReader.GetRandomVectorScorer(field, target)));
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        Search(fields[field], knnCollector, acceptDocs, VectorEncoding.BYTE, (() => flatVectorsReader.GetRandomVectorScorer(field, target)));
    }

    private void Search(FieldEntry fieldEntry, KnnCollector knnCollector, Bits acceptDocs, VectorEncoding vectorEncoding, IOSupplier<RandomVectorScorer> scorerSupplier)
    {
        if (fieldEntry.Count() == 0 || knnCollector.K() == 0 || fieldEntry.vectorEncoding != vectorEncoding)
        {
            return;
        }

        RandomVectorScorer scorer = scorerSupplier.Get();
        KnnCollector collector = new OrdinalTranslatedKnnCollector(knnCollector, scorer.OrdToDoc());
        Bits acceptedOrds = scorer.GetAcceptOrds(acceptDocs);
        if (knnCollector.K() < scorer.MaxOrd())
        {
            HnswGraphSearcher.Search(scorer, collector, GetGraph(fieldEntry), acceptedOrds);
        }
        else
        {
            // if k is larger than the number of vectors, we can just iterate over all vectors
            // and collect them
            for (int i = 0; i < scorer.MaxOrd(); i++)
            {
                if (acceptedOrds == null || acceptedOrds[i])
                {
                    if (knnCollector.EarlyTerminated())
                    {
                        break;
                    }

                    knnCollector.IncVisitedCount(1);
                    knnCollector.Collect(scorer.OrdToDoc(i), scorer.Score(i));
                }
            }
        }
    }

    public HnswGraph GetGraph(string field)
    {
        FieldInfo info = fieldInfos.FieldInfo(field);
        if (info == null)
        {
            throw new ArgumentException("No such field '" + field + "'");
        }

        FieldEntry entry = fields[field];
        if (entry != null && entry.vectorIndexLength > 0)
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
        return new OffHeapHnswGraph(entry, vectorIndex);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(flatVectorsReader, vectorIndex);
    }

    public QuantizedByteVectorValues GetQuantizedVectorValues(string field)
    {
        if (flatVectorsReader is QuantizedVectorsReader)
        {
            return ((QuantizedVectorsReader)(flatVectorsReader)).GetQuantizedVectorValues(field);
        }

        return null;
    }

    public ScalarQuantizer GetQuantizationState(string field)
    {
        if (flatVectorsReader is QuantizedVectorsReader)
        {
            return ((QuantizedVectorsReader)(flatVectorsReader)).GetQuantizationState(field);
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
        private readonly DirectMonotonicReader graphLevelNodeOffsets;
        private readonly long[] graphLevelNodeIndexOffsets;
        // Allocated to be M*2 to track the current neighbors being explored
        private readonly int[] currentNeighborsBuffer;
        internal OffHeapHnswGraph(FieldEntry entry, IndexInput vectorIndex)
        {
            this.dataIn = vectorIndex.Slice("graph-data", entry.vectorIndexOffset, entry.vectorIndexLength);
            this.nodesByLevel = entry.nodesByLevel;
            this.numLevels = entry.numLevels;
            this.entryNode = numLevels > 1 ? nodesByLevel[numLevels - 1][0] : 0;
            this.size = entry.Count();
            RandomAccessInput addressesData = vectorIndex.RandomAccessSlice(entry.offsetsOffset, entry.offsetsLength);
            this.graphLevelNodeOffsets = DirectMonotonicReader.GetInstance(entry.offsetsMeta, addressesData);
            this.currentNeighborsBuffer = new int[entry.M * 2];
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
            if (!(targetIndex >= 0))
                Debug.Fail("targetIndex>=0");
            // unsafe; no bounds checking
            dataIn.Seek(graphLevelNodeOffsets[targetIndex + graphLevelNodeIndexOffsets[level]]);
            arcCount = dataIn.ReadVInt();
            if (!(arcCount <= currentNeighborsBuffer.Length))
                Debug.Fail("too many neighbors: " + arcCount);
            if (arcCount > 0)
            {
                currentNeighborsBuffer[0] = dataIn.ReadVInt();
                for (int i = 1; i < arcCount; i++)
                {
                    currentNeighborsBuffer[i] = currentNeighborsBuffer[i - 1] + dataIn.ReadVInt();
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

        public override int NumLevels()
        {
            return numLevels;
        }

        public override int EntryNode()
        {
            return entryNode;
        }

        public override Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            if (level == 0)
            {
                return new ArrayNodesIterator(Size());
            }
            else
            {
                return new ArrayNodesIterator(nodesByLevel[level], nodesByLevel[level].Length);
            }
        }
    }
}
