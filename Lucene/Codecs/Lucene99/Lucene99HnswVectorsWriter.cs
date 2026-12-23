using static Lucene.Codecs.KnnVectorsWriter.MergedVectorValues;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using static Lucene.Util.Hnsw.HnswGraphSearcher;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using static Lucene.Util.Hnsw.HnswGraph;
using Lucene.Util.Packed;
using Lucene.Util.Quantization;
using static Lucene.Codecs.Hnsw.FlatVectorsWriter;
using Lucene.Document.Column;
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
public sealed class Lucene99HnswVectorsWriter : KnnVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99HnswVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly Lucene.Store.IndexOutput meta, vectorIndex;
    private readonly int M;
    private readonly int beamWidth;
    private readonly FlatVectorsWriter flatVectorWriter;
    private readonly FlatVectorsFormat flatVectorsFormat;
    private FlatVectorsReader flatVectorsReader;
    private bool flatWriterClosed = false;
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;
    private readonly int tinySegmentsThreshold;
    private readonly int version;
    private readonly IList<FieldWriter> fields = new List<FieldWriter>();

    /// <summary>
    /// Tracks prepared merge-scorer data so {@link #close()} can release handles that are never
    /// consumed. Closing a consumed handle is a no-op.
    /// </summary>
    private readonly IList<MergeScorerData> preparedMergeScorers = new List<MergeScorerData>();

    private bool finished;
    public Lucene99HnswVectorsWriter(SegmentWriteState state, int M, int beamWidth, FlatVectorsFormat flatVectorsFormat, FlatVectorsWriter flatVectorWriter, int numMergeWorkers, TaskExecutor mergeExec) : this(state, M, beamWidth, flatVectorsFormat, flatVectorWriter, numMergeWorkers, mergeExec, HNSW_GRAPH_THRESHOLD, VERSION_CURRENT)
    {
    }

    public Lucene99HnswVectorsWriter(SegmentWriteState state, int M, int beamWidth, FlatVectorsFormat flatVectorsFormat, FlatVectorsWriter flatVectorWriter, int numMergeWorkers, TaskExecutor mergeExec, int tinySegmentsThreshold) : this(state, M, beamWidth, flatVectorsFormat, flatVectorWriter, numMergeWorkers, mergeExec, tinySegmentsThreshold, VERSION_CURRENT)
    {
    }

    internal Lucene99HnswVectorsWriter(SegmentWriteState state, int M, int beamWidth, FlatVectorsFormat flatVectorsFormat, FlatVectorsWriter flatVectorWriter, int numMergeWorkers, TaskExecutor mergeExec, int tinySegmentsThreshold, int version)
    {
        this.M = M;
        this.flatVectorWriter = flatVectorWriter;
        this.flatVectorsFormat = flatVectorsFormat;
        this.beamWidth = beamWidth;
        this.numMergeWorkers = numMergeWorkers;
        this.mergeExec = mergeExec;
        this.tinySegmentsThreshold = tinySegmentsThreshold;
        this.version = version;
        segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.META_EXTENSION);
        string indexDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION);
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorIndex = state.directory.CreateOutput(indexDataFileName, state.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS));
            CodecUtil.WriteIndexHeader(meta, Lucene99HnswVectorsFormat.META_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorIndex, Lucene99HnswVectorsFormat.VECTOR_INDEX_CODEC_NAME, version, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override KnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        FieldWriter newField = FieldWriter<Object>.Create(flatVectorWriter.GetFlatVectorScorer(), flatVectorWriter.AddField(fieldInfo), fieldInfo, M, beamWidth, segmentWriteState.infoStream, tinySegmentsThreshold);
        fields.Add(newField);
        return newField;
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        flatVectorWriter.Flush(maxDoc, sortMap);
        foreach (FieldWriter field in fields)
        {
            if (sortMap == null)
            {
                WriteField(field);
            }
            else
            {
                WriteSortingField(field, sortMap);
            }
        }
    }

    public override void Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("already finished");
        }

        finished = true;
        if (flatWriterClosed == false)
        {
            flatVectorWriter.Finish();
        }

        if (meta != null)
        {
            // write end of fields marker
            meta.WriteInt(-1);
            CodecUtil.WriteFooter(meta);
        }

        if (vectorIndex != null)
        {
            CodecUtil.WriteFooter(vectorIndex);
        }
    }

    public override long RamBytesUsed()
    {
        long total = SHALLOW_RAM_BYTES_USED + flatVectorWriter.RamBytesUsed();
        foreach (FieldWriter field in fields)
        {
            // the field tracks the delegate field usage
            total += field.OwnRamBytesUsed();
        }

        return total;
    }

    private void WriteField(FieldWriter fieldData)
    {
        // write graph
        long vectorIndexOffset = vectorIndex.GetFilePointer();
        OnHeapHnswGraph graph = fieldData.GetGraph();
        int[][] graphLevelNodeOffsets = WriteGraph(graph);
        long vectorIndexLength = vectorIndex.GetFilePointer() - vectorIndexOffset;
        WriteMeta(fieldData.fieldInfo, vectorIndexOffset, vectorIndexLength, fieldData.GetDocsWithFieldSet().Cardinality(), graph, graphLevelNodeOffsets);
    }

    private void WriteSortingField(FieldWriter fieldData, Lucene.Index.Sorter.DocMap sortMap)
    {
        int[] ordMap = new int[fieldData.GetDocsWithFieldSet().Cardinality()]; // new ord to old ord
        int[] oldOrdMap = new int[fieldData.GetDocsWithFieldSet().Cardinality()]; // old ord to new ord
        MapOldOrdToNewOrd(fieldData.GetDocsWithFieldSet(), sortMap, oldOrdMap, ordMap, null);
        // write graph
        long vectorIndexOffset = vectorIndex.GetFilePointer();
        OnHeapHnswGraph graph = fieldData.GetGraph();
        int[][] graphLevelNodeOffsets = graph == null ? new int[0][] : new int[graph.NumLevels()][];
        HnswGraph mockGraph = ReconstructAndWriteGraph(graph, ordMap, oldOrdMap, graphLevelNodeOffsets);
        long vectorIndexLength = vectorIndex.GetFilePointer() - vectorIndexOffset;
        WriteMeta(fieldData.fieldInfo, vectorIndexOffset, vectorIndexLength, fieldData.GetDocsWithFieldSet().Cardinality(), mockGraph, graphLevelNodeOffsets);
    }

    /// <summary>
    /// Reconstructs the graph given the old and new node ids.
    /// 
    /// <p>Additionally, the graph node connections are written to the vectorIndex.
    /// </summary>
    /// <param name = "graph">The current on heap graph</param>
    /// <param name = "newToOldMap">the new node ids indexed to the old node ids</param>
    /// <param name = "oldToNewMap">the old node ids indexed to the new node ids</param>
    /// <param name = "levelNodeOffsets">where to place the new offsets for the nodes in the vector index.</param>
    /// <returns>The graph</returns>
    /// <exception cref = "IOException">if writing to vectorIndex fails</exception>
    private HnswGraph ReconstructAndWriteGraph(OnHeapHnswGraph graph, int[] newToOldMap, int[] oldToNewMap, int[][] levelNodeOffsets)
    {
        if (graph == null)
            return null;
        IList<int[]> nodesByLevel = new List<int[]>(graph.NumLevels());
        nodesByLevel.Add(null);
        int maxOrd = graph.Size();
        int[] scratch = new int[graph.MaxConn() * 2];
        Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel0 = graph.GetNodesOnLevel(0);
        levelNodeOffsets[0] = new int[nodesOnLevel0.Size()];
        while (nodesOnLevel0.HasNext())
        {
            int node = nodesOnLevel0.NextInt();
            NeighborArray neighbors = graph.GetNeighbors(0, newToOldMap[node]);
            long offset = vectorIndex.GetFilePointer();
            ReconstructAndWriteNeighbours(neighbors, oldToNewMap, scratch, maxOrd);
            levelNodeOffsets[0][node] = checked((int)(vectorIndex.GetFilePointer() - offset));
        }

        for (int level = 1; level < graph.NumLevels(); level++)
        {
            Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = graph.GetNodesOnLevel(level);
            int[] newNodes = new int[nodesOnLevel.Size()];
            for (int n = 0; nodesOnLevel.HasNext(); n++)
            {
                newNodes[n] = oldToNewMap[nodesOnLevel.NextInt()];
            }

            DummyArrays.Sort(newNodes);
            nodesByLevel.Add(newNodes);
            levelNodeOffsets[level] = new int[newNodes.Length];
            int nodeOffsetIndex = 0;
            foreach (int node in newNodes)
            {
                NeighborArray neighbors = graph.GetNeighbors(level, newToOldMap[node]);
                long offset = vectorIndex.GetFilePointer();
                ReconstructAndWriteNeighbours(neighbors, oldToNewMap, scratch, maxOrd);
                levelNodeOffsets[level][nodeOffsetIndex++] = checked((int)(vectorIndex.GetFilePointer() - offset));
            }
        }

        return new AnonymousHnswGraph(graph, nodesByLevel);
    }

    private sealed class AnonymousHnswGraph : HnswGraph
    {
        public override int NextNeighbor()
        {
            throw new NotSupportedException("Not supported on a mock graph");
        }

        public override void Seek(int level, int target)
        {
            throw new NotSupportedException("Not supported on a mock graph");
        }

        public override int Size()
        {
            return graph.Size();
        }

        public override int NumLevels()
        {
            return graph.NumLevels();
        }

        public override int MaxConn()
        {
            return graph.MaxConn();
        }

        public override int EntryNode()
        {
            throw new NotSupportedException("Not supported on a mock graph");
        }

        public override int NeighborCount()
        {
            throw new NotSupportedException("Not supported on a mock graph");
        }

        public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            if (level == 0)
            {
                return graph.GetNodesOnLevel(0);
            }
            else
            {
                return new ArrayNodesIterator(nodesByLevel[level]);
            }
        }

        private readonly OnHeapHnswGraph graph;
        private readonly IList<int[]> nodesByLevel;
        public AnonymousHnswGraph(OnHeapHnswGraph graph, IList<int[]> nodesByLevel)
        {
            this.graph = graph;
            this.nodesByLevel = nodesByLevel;
        }
    }

    private void ReconstructAndWriteNeighbours(NeighborArray neighbors, int[] oldToNewMap, int[] scratch, int maxOrd)
    {
        int size = neighbors.Size();
        // Destructively modify; it's ok we are discarding it after this
        int[] nnodes = neighbors.Nodes();
        for (int i = 0; i < size; i++)
        {
            nnodes[i] = oldToNewMap[nnodes[i]];
        }

        DummyArrays.Sort(nnodes, 0, size);
        int actualSize = 0;
        if (size > 0)
        {
            scratch[0] = nnodes[0];
            actualSize = 1;
        }

        // Now that we have sorted, do delta encoding to minimize the required bits to store the
        // information
        for (int i = 1; i < size; i++)
        {
            if (Asserts.Enabled && !(nnodes[i] < maxOrd))
                throw new InvalidOperationException("node too large: " + nnodes[i] + ">=" + maxOrd);
            if (nnodes[i - 1] == nnodes[i])
            {
                continue;
            }

            scratch[actualSize++] = nnodes[i] - nnodes[i - 1];
        }

        // Write the size after duplicates are removed
        vectorIndex.WriteVInt(actualSize);
        if (version >= VERSION_GROUPVARINT)
        {
            vectorIndex.WriteGroupVInts(scratch, actualSize);
        }
        else
        {
            for (int i = 0; i < actualSize; i++)
            {
                vectorIndex.WriteVInt(scratch[i]);
            }
        }
    }

    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        MergeScorerData mergeScorerData = flatVectorWriter.MergeOneFlatVectorFieldForMergeScorer(fieldInfo, mergeState, this.BuildsGraph);
        if (mergeScorerData != null)
        {
            preparedMergeScorers.Add(mergeScorerData);
        }

        return (() =>
        {
            // Bail out before the potentially heavy graph build if the merge was already aborted
            mergeState.CheckAborted();
            // Lazily finish flat writer and open a reader for the written segment
            EnsureFlatReaderOpen();
            // Get the vector values and scorer supplier from the written segment
            KnnVectorValues vectorValues = fieldInfo.GetVectorEncoding() switch
            {
				VectorEncoding.BYTE => flatVectorsReader.GetByteVectorValues(fieldInfo.name),
                VectorEncoding.FLOAT16 => flatVectorsReader.GetFloat16VectorValues(fieldInfo.name),
                VectorEncoding.FLOAT32 => flatVectorsReader.GetFloatVectorValues(fieldInfo.name)};
            int totalVectorCount = vectorValues == null ? 0 : vectorValues.Size();
            if (BuildsGraph(totalVectorCount))
            {
                CloseableRandomVectorScorerSupplier mergeScorer = MergeScorerSupplier(fieldInfo, mergeScorerData);
                if (mergeScorer != null)
                {
                    try
                    {
                        BuildAndWriteGraph(fieldInfo, mergeState, vectorValues, mergeScorer, totalVectorCount);
                    }
                    catch (Exception t)
                    {
                        IOUtils.CloseWhileSuppressingExceptions(t, mergeScorer);
                        throw;
                    }

                    IOUtils.Dispose(mergeScorer);
                }
                else
                {
                    RandomVectorScorerSupplier scorerSupplier = flatVectorsReader.GetFlatVectorScorer(fieldInfo.GetName()).GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), vectorValues);
                    BuildAndWriteGraph(fieldInfo, mergeState, vectorValues, scorerSupplier, totalVectorCount);
                }
            }
            else
            {
                WriteMeta(fieldInfo, vectorIndex.GetFilePointer(), 0L, totalVectorCount, null, null);
            }
        });
    }

    /// <summary>
    /// Returns the merge scorer the flat writer prepared, or the one the reader builds from the merged
    /// vectors. Returns {@code null} if neither path supports the field.
    /// </summary>
    private CloseableRandomVectorScorerSupplier MergeScorerSupplier(FieldInfo fieldInfo, MergeScorerData prepared)
    {
        if (prepared != null)
        {
            CloseableRandomVectorScorerSupplier supplier = prepared.ScorerSupplier(flatVectorsReader);
            if (supplier != null)
            {
                return supplier;
            }
        }

        if (flatVectorsReader is QuantizedVectorsReader quantizedVectorsReader && fieldInfo.GetVectorEncoding().IsFloatingPoint())
        {
            return quantizedVectorsReader.GetRandomVectorScorerSupplierForMerge(fieldInfo, segmentWriteState.WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.RANDOM));
        }

        return null;
    }

    private void BuildAndWriteGraph(FieldInfo fieldInfo, MergeState mergeState, KnnVectorValues vectorValues, RandomVectorScorerSupplier scorerSupplier, int totalVectorCount)
    {
        long vectorIndexOffset = vectorIndex.GetFilePointer();
        OnHeapHnswGraph graph = null;
        int[][] vectorIndexNodeOffsets = null;
        HnswGraphMerger merger = CreateGraphMerger(fieldInfo, scorerSupplier, mergeState.intraMergeTaskExecutor == null ? null : new TaskExecutor(mergeState.intraMergeTaskExecutor), numMergeWorkers, mergeState.CheckAborted);
        for (int i = 0; i < mergeState.liveDocs.Length; i++)
        {
            if (HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
            {
                merger.AddReader(mergeState.knnVectorsReaders[i], mergeState.docMaps[i], mergeState.liveDocs[i]);
            }
        }

        graph = merger.Merge(vectorValues, segmentWriteState.infoStream, totalVectorCount);
        vectorIndexNodeOffsets = WriteGraph(graph);
        long vectorIndexLength = vectorIndex.GetFilePointer() - vectorIndexOffset;
        WriteMeta(fieldInfo, vectorIndexOffset, vectorIndexLength, totalVectorCount, graph, vectorIndexNodeOffsets);
    }

    private void EnsureFlatReaderOpen()
    {
        if (flatVectorsReader == null)
        {
            flatVectorWriter.Finish();
            flatVectorWriter.Dispose();
            flatWriterClosed = true;
            SegmentReadState readState = new SegmentReadState(segmentWriteState.directory, segmentWriteState.segmentInfo, segmentWriteState.fieldInfos, segmentWriteState.context.Union(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.RANDOM), segmentWriteState.segmentSuffix);
            flatVectorsReader = flatVectorsFormat.FieldsReader(readState);
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "graph">Write the graph in a compressed format</param>
    /// <returns>The non-cumulative offsets for the nodes. Should be used to create cumulative offsets.</returns>
    /// <exception cref = "IOException">if writing to vectorIndex fails</exception>
    private int[][] WriteGraph(OnHeapHnswGraph graph)
    {
        if (graph == null)
            return new int[0][];
        // write vectors' neighbours on each level into the vectorIndex file
        int countOnLevel0 = graph.Size();
        int[][] offsets = new int[graph.NumLevels()][];
        int[] scratch = new int[graph.MaxConn() * 2];
        for (int level = 0; level < graph.NumLevels(); level++)
        {
            Lucene.Util.Hnsw.HnswGraph.NodesIterator sortedNodes = graph.GetSortedNodes(level);
            offsets[level] = new int[sortedNodes.Size()];
            int nodeOffsetId = 0;
            while (sortedNodes.HasNext())
            {
                NeighborArray neighbors = graph.GetNeighbors(level, sortedNodes.Next());
                int size = neighbors.Size();
                // Write size in VInt as the neighbors list is typically small
                long offsetStart = vectorIndex.GetFilePointer();
                int[] nnodes = neighbors.Nodes();
                DummyArrays.Sort(nnodes, 0, size);
                // Now that we have sorted, do delta encoding to minimize the required bits to store the
                // information
                int actualSize = 0;
                if (size > 0)
                {
                    scratch[0] = nnodes[0];
                    actualSize = 1;
                }

                for (int i = 1; i < size; i++)
                {
                    if (Asserts.Enabled && !(nnodes[i] < countOnLevel0))
                        throw new InvalidOperationException("node too large: " + nnodes[i] + ">=" + countOnLevel0);
                    if (nnodes[i - 1] == nnodes[i])
                    {
                        continue;
                    }

                    scratch[actualSize++] = nnodes[i] - nnodes[i - 1];
                }

                // Write the size after duplicates are removed
                vectorIndex.WriteVInt(actualSize);
                if (version >= VERSION_GROUPVARINT)
                {
                    vectorIndex.WriteGroupVInts(scratch, actualSize);
                }
                else
                {
                    for (int i = 0; i < actualSize; i++)
                    {
                        vectorIndex.WriteVInt(scratch[i]);
                    }
                }

                offsets[level][nodeOffsetId++] = checked((int)(vectorIndex.GetFilePointer() - offsetStart));
            }
        }

        return offsets;
    }

    private void WriteMeta(FieldInfo field, long vectorIndexOffset, long vectorIndexLength, int count, HnswGraph graph, int[][] graphLevelNodeOffsets)
    {
        meta.WriteInt(field.number);
        meta.WriteInt(field.GetVectorEncoding().Ordinal());
        meta.WriteInt(DistFuncToOrd(field.GetVectorSimilarityFunction()));
        meta.WriteVLong(vectorIndexOffset);
        meta.WriteVLong(vectorIndexLength);
        meta.WriteVInt(field.GetVectorDimension());
        meta.WriteInt(count);
        // write graph nodes on each level
        if (graph == null)
        {
            meta.WriteVInt(M);
            meta.WriteVInt(0);
        }
        else
        {
            meta.WriteVInt(graph.MaxConn());
            meta.WriteVInt(graph.NumLevels());
            long valueCount = 0;
            for (int level = 0; level < graph.NumLevels(); level++)
            {
                Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = graph.GetNodesOnLevel(level);
                valueCount += nodesOnLevel.Size();
                if (level > 0)
                {
                    int[] nol = new int[nodesOnLevel.Size()];
                    int numberConsumed = nodesOnLevel.Consume(nol);
                    DummyArrays.Sort(nol);
                    if (Asserts.Enabled && !(numberConsumed == nodesOnLevel.Size()))
                        throw new InvalidOperationException("numberConsumed==nodesOnLevel.Count");
                    // number of nodes on a level
                    meta.WriteVInt(nol.Length);
                    for (int i = nodesOnLevel.Size() - 1; i > 0; --i)
                    {
                        nol[i] -= nol[i - 1];
                    }

                    foreach (int n in nol)
                    {
                        if (Asserts.Enabled && !(n >= 0))
                            throw new InvalidOperationException("delta encoding for nodes failed; expected nodes to be sorted");
                        meta.WriteVInt(n);
                    }
                }
                else
                {
                    if (Asserts.Enabled && !(nodesOnLevel.Size() == count))
                        throw new InvalidOperationException("Level 0 expects to have all nodes");
                }
            }

            long start = vectorIndex.GetFilePointer();
            meta.WriteLong(start);
            meta.WriteVInt(DIRECT_MONOTONIC_BLOCK_SHIFT);
            DirectMonotonicWriter memoryOffsetsWriter = DirectMonotonicWriter.GetInstance(meta, vectorIndex, valueCount, DIRECT_MONOTONIC_BLOCK_SHIFT);
            long cumulativeOffsetSum = 0;
            foreach (int[] levelOffsets in graphLevelNodeOffsets)
            {
                foreach (int v in levelOffsets)
                {
                    memoryOffsetsWriter.Add(cumulativeOffsetSum);
                    cumulativeOffsetSum += v;
                }
            }

            memoryOffsetsWriter.Finish();
            meta.WriteLong(vectorIndex.GetFilePointer() - start);
        }
    }

    private HnswGraphMerger CreateGraphMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, TaskExecutor parallelMergeTaskExecutor, int numParallelMergeWorkers, IORunnable abortCheck)
    {
        if (mergeExec != null)
        {
            return new ConcurrentHnswMerger(fieldInfo, scorerSupplier, M, beamWidth, mergeExec, numMergeWorkers, abortCheck);
        }

        if (parallelMergeTaskExecutor != null && numParallelMergeWorkers > 1)
        {
            return new ConcurrentHnswMerger(fieldInfo, scorerSupplier, M, beamWidth, parallelMergeTaskExecutor, numParallelMergeWorkers, abortCheck);
        }

        return new IncrementalHnswGraphMerger(fieldInfo, scorerSupplier, M, beamWidth, abortCheck);
    }

    public override void Dispose()
    {
        // Release handles left by aborted merges, fields that built no graph after deletions, and
        // fields skipped after another graph build failed.
        IDisposable handles = WrapperUtils.Create(() => IOUtils.Dispose(preparedMergeScorers));
        if (flatWriterClosed)
        {
            IOUtils.Dispose(meta, vectorIndex, flatVectorsReader, handles);
        }
        else
        {
            IOUtils.Dispose(meta, vectorIndex, flatVectorWriter, flatVectorsReader, handles);
        }
    }

    internal static int DistFuncToOrd(VectorSimilarityFunction func)
    {
        for (int i = 0; i < SIMILARITY_FUNCTIONS.Count; i++)
        {
            if (SIMILARITY_FUNCTIONS[i].Equals(func))
            {
                return (byte)(i);
            }
        }

        throw new ArgumentException("invalid distance function: " + func);
    }

    private bool BuildsGraph(int numVectors)
    {
        return numVectors > 0 && ShouldCreateGraph(tinySegmentsThreshold, numVectors);
    }

    private static bool ShouldCreateGraph(int k, int numNodes)
    {
        if (k <= 0)
        {
            return true;
        }

        int expectedVisitedNodes = ExpectedVisitedNodes(k, numNodes);
        return numNodes > expectedVisitedNodes && expectedVisitedNodes > 0;
    }

    private class FieldWriter<T> : KnnFieldVectorsWriter<T>, FieldWriter
        where T: class
    {
        private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldWriter<T>));
        internal readonly FieldInfo fieldInfo;
        FieldInfo FieldWriter.fieldInfo => fieldInfo;
        // only created when needed
        private HnswGraphBuilder hnswGraphBuilder;
        private int lastDocID = -1;
        private int node = 0;
        private readonly FlatFieldVectorsWriter<T> flatFieldVectorsWriter;
        private readonly int graphThreshold;
        private readonly int M;
        private readonly int beamWidth;
        private readonly InfoStream infoStream;
        private readonly RandomVectorScorerSupplier scorerSupplier;
        internal static FieldWriter Create(FlatVectorsScorer scorer, FlatFieldVectorsWriter flatFieldVectorsWriter, FieldInfo fieldInfo, int M, int beamWidth, InfoStream infoStream, int tinySegmentsThreshold)
        {
            return fieldInfo.GetVectorEncoding() switch
            {
                VectorEncoding.BYTE =>(FieldWriter) new FieldWriter<byte[]>(scorer, (FlatFieldVectorsWriter<byte[]>)(flatFieldVectorsWriter), fieldInfo, M, beamWidth, infoStream, tinySegmentsThreshold),
                VectorEncoding.FLOAT16 => (FieldWriter)new FieldWriter<short[]>(scorer, (FlatFieldVectorsWriter<short[]>)(flatFieldVectorsWriter), fieldInfo, M, beamWidth, infoStream, tinySegmentsThreshold),
                VectorEncoding.FLOAT32 => (FieldWriter)new FieldWriter<float[]>(scorer, (FlatFieldVectorsWriter<float[]>)(flatFieldVectorsWriter), fieldInfo, M, beamWidth, infoStream, tinySegmentsThreshold)};
        }

        internal FieldWriter(FlatVectorsScorer scorer, FlatFieldVectorsWriter<T> flatFieldVectorsWriter, FieldInfo fieldInfo, int M, int beamWidth, InfoStream infoStream, int tinySegmentsThreshold)
        {
            this.fieldInfo = fieldInfo;
            this.M = M;
            this.beamWidth = beamWidth;
            this.infoStream = infoStream;
            this.flatFieldVectorsWriter = Objects.RequireNonNull(flatFieldVectorsWriter);
            this.graphThreshold = tinySegmentsThreshold;
            this.scorerSupplier = scorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), flatFieldVectorsWriter.AsKnnVectorValues(fieldInfo.GetVectorEncoding(), fieldInfo.GetVectorDimension()));
            if (graphThreshold <= 0)
            {
                // Initialize graph builder if optimization is disabled
                InitializeGraphBuilder();
            }
        }

        private void InitializeGraphBuilder()
        {
            if (hnswGraphBuilder != null)
            {
                return;
            }

            this.hnswGraphBuilder = HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, HnswGraphBuilder.randSeed);
            this.hnswGraphBuilder.SetInfoStream(infoStream);
        }

        private void ReplayBufferedVectors()
        {
            for (int i = 0; i < flatFieldVectorsWriter.GetVectors().Count; i++)
            {
                hnswGraphBuilder.AddGraphNode(i);
            }
        }

        public override void AddValue(int docID, T vectorValue)
        {
            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            flatFieldVectorsWriter.AddValue(docID, vectorValue);
            // Check if we need to initialize graph builder for tiny segment optimization
            if (hnswGraphBuilder == null && ShouldCreateGraph(graphThreshold, node + 1))
            {
                InitializeGraphBuilder();
                ReplayBufferedVectors();
            }
            else if (hnswGraphBuilder != null)
            {
                // Graph builder is active, add to graph
                hnswGraphBuilder.AddGraphNode(node);
            }

            node++;
            lastDocID = docID;
        }

        /// <summary>
        /// Adds the batch to the flat writer, then to the graph. If the batch takes the field past the
        /// tiny-segment threshold, the graph is created and every buffered vector is replayed, in the
        /// same order as {@link #addValue} would insert them.
        /// </summary>
        public override void AddDenseValues(int firstDocID, VectorValuesCursor<T> values)
        {
            if (Asserts.Enabled && !(firstDocID > lastDocID))
                throw new InvalidOperationException("firstDocID>lastDocID");
            int count = values.Size();
            if (count == 0)
            {
                return;
            }

            flatFieldVectorsWriter.AddDenseValues(firstDocID, values);
            int firstNode = node;
            node += count;
            lastDocID = firstDocID + count - 1;
            if (hnswGraphBuilder != null)
            {
                for (int ord = firstNode; ord < node; ord++)
                {
                    hnswGraphBuilder.AddGraphNode(ord);
                }
            }
            else if (ShouldCreateGraph(graphThreshold, node))
            {
                InitializeGraphBuilder();
                ReplayBufferedVectors();
            }
        }

        public virtual DocsWithFieldSet GetDocsWithFieldSet()
        {
            return flatFieldVectorsWriter.GetDocsWithFieldSet();
        }

        public override T CopyValue(T vectorValue)
        {
            throw new NotSupportedException();
        }

        public virtual OnHeapHnswGraph GetGraph()
        {
            if (Asserts.Enabled && !(flatFieldVectorsWriter.IsFinished()))
                throw new InvalidOperationException("flatFieldVectorsWriter.IsFinished()");
            if (hnswGraphBuilder != null && node > 0)
            {
                return hnswGraphBuilder.GetCompletedGraph();
            }
            else
            {
                // No graph
                return null;
            }
        }

        public long OwnRamBytesUsed()
        {
            long total = SHALLOW_SIZE;
            if (hnswGraphBuilder != null)
            {
                total += hnswGraphBuilder.GetGraph().RamBytesUsed();
            }

            return total;
        }

        public override long RamBytesUsed()
        {
            return OwnRamBytesUsed() + flatFieldVectorsWriter.RamBytesUsed();
        }
    }

    private interface FieldWriter: KnnFieldVectorsWriter
    {
        FieldInfo fieldInfo { get; }
        long OwnRamBytesUsed();
        OnHeapHnswGraph GetGraph();
        DocsWithFieldSet GetDocsWithFieldSet();
    }
}
