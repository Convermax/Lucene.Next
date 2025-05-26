using static Org.Apache.Lucene.Codecs.KnnVectorsWriter.MergedVectorValues;
using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using static Org.Apache.Lucene.Util.Hnsw.HnswGraph;
using Org.Apache.Lucene.Util.Packed;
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
public sealed class Lucene99HnswVectorsWriter : KnnVectorsWriter
{
    private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99HnswVectorsWriter));
    private readonly SegmentWriteState segmentWriteState;
    private readonly Org.Apache.Lucene.Store.IndexOutput meta, vectorIndex;
    private readonly int M;
    private readonly int beamWidth;
    private readonly FlatVectorsWriter flatVectorWriter;
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;
    private readonly IList<FieldWriter<object>> fields = new List();
    private bool finished;
    public Lucene99HnswVectorsWriter(SegmentWriteState state, int M, int beamWidth, FlatVectorsWriter flatVectorWriter, int numMergeWorkers, TaskExecutor mergeExec)
    {
        this.M = M;
        this.flatVectorWriter = flatVectorWriter;
        this.beamWidth = beamWidth;
        this.numMergeWorkers = numMergeWorkers;
        this.mergeExec = mergeExec;
        segmentWriteState = state;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.META_EXTENSION);
        string indexDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION);
        bool success = false;
        try
        {
            meta = state.directory.CreateOutput(metaFileName, state.context);
            vectorIndex = state.directory.CreateOutput(indexDataFileName, state.context);
            CodecUtil.WriteIndexHeader(meta, Lucene99HnswVectorsFormat.META_CODEC_NAME, Lucene99HnswVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(vectorIndex, Lucene99HnswVectorsFormat.VECTOR_INDEX_CODEC_NAME, Lucene99HnswVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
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

    public override KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
    {
        FieldWriter<object> newField = FieldWriter.Create(flatVectorWriter.GetFlatVectorScorer(), flatVectorWriter.AddField(fieldInfo), fieldInfo, M, beamWidth, segmentWriteState.infoStream);
        fields.Add(newField);
        return newField;
    }

    public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        flatVectorWriter.Flush(maxDoc, sortMap);
        foreach (FieldWriter<object> field in fields)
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
        flatVectorWriter.Finish();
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
        long total = SHALLOW_RAM_BYTES_USED;
        foreach (FieldWriter<object> field in fields)
        {
            // the field tracks the delegate field usage
            total += field.RamBytesUsed();
        }

        return total;
    }

    private void WriteField(FieldWriter<object> fieldData)
    {
        // write graph
        long vectorIndexOffset = vectorIndex.GetFilePointer();
        OnHeapHnswGraph graph = fieldData.GetGraph();
        int[][] graphLevelNodeOffsets = WriteGraph(graph);
        long vectorIndexLength = vectorIndex.GetFilePointer() - vectorIndexOffset;
        WriteMeta(fieldData.fieldInfo, vectorIndexOffset, vectorIndexLength, fieldData.GetDocsWithFieldSet().Cardinality(), graph, graphLevelNodeOffsets);
    }

    private void WriteSortingField(FieldWriter<object> fieldData, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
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
        IList<int[]> nodesByLevel = new List(graph.NumLevels());
        nodesByLevel.Add(null);
        int maxOrd = graph.Count();
        Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel0 = graph.GetNodesOnLevel(0);
        levelNodeOffsets[0] = new int[nodesOnLevel0.Count()];
        while (nodesOnLevel0.HasNext())
        {
            int node = nodesOnLevel0.NextInt();
            NeighborArray neighbors = graph.GetNeighbors(0, newToOldMap[node]);
            long offset = vectorIndex.GetFilePointer();
            ReconstructAndWriteNeighbours(neighbors, oldToNewMap, maxOrd);
            levelNodeOffsets[0][node] = Math.ToIntExact(vectorIndex.GetFilePointer() - offset);
        }

        for (int level = 1; level < graph.NumLevels(); level++)
        {
            Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = graph.GetNodesOnLevel(level);
            int[] newNodes = new int[nodesOnLevel.Count()];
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
                ReconstructAndWriteNeighbours(neighbors, oldToNewMap, maxOrd);
                levelNodeOffsets[level][nodeOffsetIndex++] = Math.ToIntExact(vectorIndex.GetFilePointer() - offset);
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
            return graph.Count();
        }

        public override int NumLevels()
        {
            return graph.NumLevels();
        }

        public override int EntryNode()
        {
            throw new NotSupportedException("Not supported on a mock graph");
        }

        public override Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            if (level == 0)
            {
                return graph.GetNodesOnLevel(0);
            }
            else
            {
                return new ArrayNodesIterator(nodesByLevel[level], nodesByLevel[level].length);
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

    private void ReconstructAndWriteNeighbours(NeighborArray neighbors, int[] oldToNewMap, int maxOrd)
    {
        int size = neighbors.Count();
        vectorIndex.WriteVInt(size);
        // Destructively modify; it's ok we are discarding it after this
        int[] nnodes = neighbors.Nodes();
        for (int i = 0; i < size; i++)
        {
            nnodes[i] = oldToNewMap[nnodes[i]];
        }

        DummyArrays.Sort(nnodes, 0, size);
        // Now that we have sorted, do delta encoding to minimize the required bits to store the
        // information
        for (int i = size - 1; i > 0; --i)
        {
            if (!(nnodes[i] < maxOrd))
                Debug.Fail("node too large: " + nnodes[i] + ">=" + maxOrd);
            nnodes[i] -= nnodes[i - 1];
        }

        for (int i = 0; i < size; i++)
        {
            vectorIndex.WriteVInt(nnodes[i]);
        }
    }

    public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        CloseableRandomVectorScorerSupplier scorerSupplier = flatVectorWriter.MergeOneFieldToIndex(fieldInfo, mergeState);
        bool success = false;
        try
        {
            long vectorIndexOffset = vectorIndex.GetFilePointer();
            // build the graph using the temporary vector data
            // we use Lucene99HnswVectorsReader.DenseOffHeapVectorValues for the graph construction
            // doesn't need to know docIds
            // TODO: separate random access vector values from DocIdSetIterator?
            OnHeapHnswGraph graph = null;
            int[][] vectorIndexNodeOffsets = null;
            if (scorerSupplier.TotalVectorCount() > 0)
            {
                // build graph
                HnswGraphMerger merger = CreateGraphMerger(fieldInfo, scorerSupplier, mergeState.intraMergeTaskExecutor == null ? null : new TaskExecutor(mergeState.intraMergeTaskExecutor), numMergeWorkers);
                for (int i = 0; i < mergeState.liveDocs.Length; i++)
                {
                    if (HasVectorValues(mergeState.fieldInfos[i], fieldInfo.name))
                    {
                        merger.AddReader(mergeState.knnVectorsReaders[i], mergeState.docMaps[i], mergeState.liveDocs[i]);
                    }
                }

                KnnVectorValues mergedVectorValues = null;
                switch (fieldInfo.GetVectorEncoding())
                {
                    case BYTE:
                        mergedVectorValues = KnnVectorsWriter.MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                    case FLOAT32:
                        mergedVectorValues = KnnVectorsWriter.MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                }

                graph = merger.Merge(mergedVectorValues, segmentWriteState.infoStream, scorerSupplier.TotalVectorCount());
                vectorIndexNodeOffsets = WriteGraph(graph);
            }

            long vectorIndexLength = vectorIndex.GetFilePointer() - vectorIndexOffset;
            WriteMeta(fieldInfo, vectorIndexOffset, vectorIndexLength, scorerSupplier.TotalVectorCount(), graph, vectorIndexNodeOffsets);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(scorerSupplier);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(scorerSupplier);
            }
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
            return new int[0][0];
        // write vectors' neighbours on each level into the vectorIndex file
        int countOnLevel0 = graph.Count();
        int[][] offsets = new int[graph.NumLevels()][];
        for (int level = 0; level < graph.NumLevels(); level++)
        {
            int[] sortedNodes = NodesIterator.GetSortedNodes(graph.GetNodesOnLevel(level));
            offsets[level] = new int[sortedNodes.Length];
            int nodeOffsetId = 0;
            foreach (int node in sortedNodes)
            {
                NeighborArray neighbors = graph.GetNeighbors(level, node);
                int size = neighbors.Count();
                // Write size in VInt as the neighbors list is typically small
                long offsetStart = vectorIndex.GetFilePointer();
                vectorIndex.WriteVInt(size);
                // Destructively modify; it's ok we are discarding it after this
                int[] nnodes = neighbors.Nodes();
                DummyArrays.Sort(nnodes, 0, size);
                // Now that we have sorted, do delta encoding to minimize the required bits to store the
                // information
                for (int i = size - 1; i > 0; --i)
                {
                    if (!(nnodes[i] < countOnLevel0))
                        Debug.Fail("node too large: " + nnodes[i] + ">=" + countOnLevel0);
                    nnodes[i] -= nnodes[i - 1];
                }

                for (int i = 0; i < size; i++)
                {
                    vectorIndex.WriteVInt(nnodes[i]);
                }

                offsets[level][nodeOffsetId++] = Math.ToIntExact(vectorIndex.GetFilePointer() - offsetStart);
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
        meta.WriteVInt(M);
        // write graph nodes on each level
        if (graph == null)
        {
            meta.WriteVInt(0);
        }
        else
        {
            meta.WriteVInt(graph.NumLevels());
            long valueCount = 0;
            for (int level = 0; level < graph.NumLevels(); level++)
            {
                Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = graph.GetNodesOnLevel(level);
                valueCount += nodesOnLevel.Count();
                if (level > 0)
                {
                    int[] nol = new int[nodesOnLevel.Count()];
                    int numberConsumed = nodesOnLevel.Consume(nol);
                    DummyArrays.Sort(nol);
                    if (!(numberConsumed == nodesOnLevel.Count()))
                        Debug.Fail("numberConsumed==nodesOnLevel.Count");
                    // number of nodes on a level
                    meta.WriteVInt(nol.Length);
                    for (int i = nodesOnLevel.Count() - 1; i > 0; --i)
                    {
                        nol[i] -= nol[i - 1];
                    }

                    foreach (int n in nol)
                    {
                        if (!(n >= 0))
                            Debug.Fail("delta encoding for nodes failed; expected nodes to be sorted");
                        meta.WriteVInt(n);
                    }
                }
                else
                {
                    if (!(nodesOnLevel.Count() == count))
                        Debug.Fail("Level 0 expects to have all nodes");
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

    private HnswGraphMerger CreateGraphMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, TaskExecutor parallelMergeTaskExecutor, int numParallelMergeWorkers)
    {
        if (mergeExec != null)
        {
            return new ConcurrentHnswMerger(fieldInfo, scorerSupplier, M, beamWidth, mergeExec, numMergeWorkers);
        }

        if (parallelMergeTaskExecutor != null)
        {
            return new ConcurrentHnswMerger(fieldInfo, scorerSupplier, M, beamWidth, parallelMergeTaskExecutor, numParallelMergeWorkers);
        }

        return new IncrementalHnswGraphMerger(fieldInfo, scorerSupplier, M, beamWidth);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(meta, vectorIndex, flatVectorWriter);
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

    private class FieldWriter<T> : KnnFieldVectorsWriter<T>
    {
        private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldWriter));
        private readonly FieldInfo fieldInfo;
        private readonly HnswGraphBuilder hnswGraphBuilder;
        private int lastDocID = -1;
        private int node = 0;
        private readonly FlatFieldVectorsWriter<T> flatFieldVectorsWriter;
        internal static FieldWriter<object> Create(FlatVectorsScorer scorer, FlatFieldVectorsWriter<object> flatFieldVectorsWriter, FieldInfo fieldInfo, int M, int beamWidth, InfoStream infoStream)
        {
            return fieldInfo.GetVectorEncoding() switch
            {
                BYTE => new FieldWriter(scorer, (FlatFieldVectorsWriter<byte[]>)(flatFieldVectorsWriter), fieldInfo, M, beamWidth, infoStream),
                FLOAT32 => new FieldWriter(scorer, (FlatFieldVectorsWriter<float[]>)(flatFieldVectorsWriter), fieldInfo, M, beamWidth, infoStream)};
        }

        internal FieldWriter(FlatVectorsScorer scorer, FlatFieldVectorsWriter<T> flatFieldVectorsWriter, FieldInfo fieldInfo, int M, int beamWidth, InfoStream infoStream)
        {
            this.fieldInfo = fieldInfo;
            RandomVectorScorerSupplier scorerSupplier = fieldInfo.GetVectorEncoding() switch
            {
                BYTE => scorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), ByteVectorValues.FromBytes((IList<byte[]>)(flatFieldVectorsWriter.GetVectors()), fieldInfo.GetVectorDimension())),
                FLOAT32 => scorer.GetRandomVectorScorerSupplier(fieldInfo.GetVectorSimilarityFunction(), FloatVectorValues.FromFloats((IList<float[]>)(flatFieldVectorsWriter.GetVectors()), fieldInfo.GetVectorDimension()))};
            hnswGraphBuilder = HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, HnswGraphBuilder.randSeed);
            hnswGraphBuilder.SetInfoStream(infoStream);
            this.flatFieldVectorsWriter = Objects.RequireNonNull(flatFieldVectorsWriter);
        }

        public override void AddValue(int docID, T vectorValue)
        {
            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            flatFieldVectorsWriter.AddValue(docID, vectorValue);
            hnswGraphBuilder.AddGraphNode(node);
            node++;
            lastDocID = docID;
        }

        public virtual DocsWithFieldSet GetDocsWithFieldSet()
        {
            return flatFieldVectorsWriter.GetDocsWithFieldSet();
        }

        public override T CopyValue(T vectorValue)
        {
            throw new NotSupportedException();
        }

        internal virtual OnHeapHnswGraph GetGraph()
        {
            if (!(flatFieldVectorsWriter.IsFinished()))
                Debug.Fail("flatFieldVectorsWriter.IsFinished()");
            if (node > 0)
            {
                return hnswGraphBuilder.GetCompletedGraph();
            }
            else
            {
                return null;
            }
        }

        public override long RamBytesUsed()
        {
            return SHALLOW_SIZE + flatFieldVectorsWriter.RamBytesUsed() + hnswGraphBuilder.GetGraph().RamBytesUsed();
        }
    }
}
