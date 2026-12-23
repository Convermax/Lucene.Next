using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Util.Hnsw;
public class ConcurrentHnswMerger : IncrementalHnswGraphMerger
{
    private readonly TaskExecutor taskExecutor;
    private readonly int numWorker;
    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker) : this(fieldInfo, scorerSupplier, M, beamWidth, taskExecutor, numWorker, null)
    {
    }

    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    /// <param name = "abortCheck">optional check invoked before every node insertion during graph construction;
    /// may throw {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to abort the
    /// build when the surrounding merge has been aborted, or null</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker, IORunnable abortCheck) : base(fieldInfo, scorerSupplier, M, beamWidth, abortCheck)
    {
        this.taskExecutor = taskExecutor;
        this.numWorker = numWorker;
    }

    protected override HnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        OnHeapHnswGraph graph;
        Lucene.Util.BitSet initializedNodes = null;
        InitializedHnswGraphBuilder.PrunedGraph prunedGraph = null;

        if (largestGraphReader == null)
        {
            graph = new OnHeapHnswGraph(M, maxOrd);
        }
        else
        {
            KnnVectorsReader initReader = largestGraphReader.reader;
            MergeState.DocMap initDocMap = largestGraphReader.initDocMap;
            int initGraphSize = largestGraphReader.graphSize;
            HnswGraph initializerGraph = ((HnswGraphProvider)(initReader)).GetGraph(fieldInfo.name);
            if (initializerGraph.Size() == 0)
            {
                graph = new OnHeapHnswGraph(M, maxOrd);
            }
            else
            {
                initializedNodes = new FixedBitSet(maxOrd);
                int[] oldToNewOrdinalMap = GetNewOrdMapping(fieldInfo, initReader, initDocMap, initGraphSize, mergedVectorValues, initializedNodes);
                InitializedHnswGraphBuilder.PrunedGraph result = InitializedHnswGraphBuilder.PruneGraph(scorerSupplier, beamWidth, initializerGraph, oldToNewOrdinalMap, maxOrd, abortCheck);
                graph = result.Graph();
                prunedGraph = result.hasDeletes ? result : null;
            }
        }

        return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, beamWidth, graph, initializedNodes, prunedGraph);
    }

    /// <summary>
    /// Creates a new mapping from old ordinals to new ordinals and returns the total number of vectors
    /// in the newly merged segment.
    /// </summary>
    /// <param name = "mergedVectorValues">vector values in the merged segment</param>
    /// <param name = "initializedNodes">track what nodes have been initialized</param>
    /// <returns>the mapping from old ordinals to new ordinals</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    private static int[] GetNewOrdMapping(FieldInfo fieldInfo, KnnVectorsReader initReader, MergeState.DocMap initDocMap, int initGraphSize, KnnVectorValues mergedVectorValues, Lucene.Util.BitSet initializedNodes)
    {
        KnnVectorValues.DocIndexIterator initializerIterator = null;
        switch (fieldInfo.GetVectorEncoding())
        {
            case VectorEncoding.BYTE:
                initializerIterator = initReader.GetByteVectorValues(fieldInfo.name).GetEnumerator();
                break;
            case VectorEncoding.FLOAT16:
                initializerIterator = initReader.GetFloat16VectorValues(fieldInfo.name).GetEnumerator();
                break;
            case VectorEncoding.FLOAT32:
                initializerIterator = initReader.GetFloatVectorValues(fieldInfo.name).GetEnumerator();
                break;
        }

        IntIntHashMap newIdToOldOrdinal = new IntIntHashMap(initGraphSize);
        int maxNewDocID = -1;
        for (int docId = initializerIterator.NextDoc(); docId != NO_MORE_DOCS; docId = initializerIterator.NextDoc())
        {
            int newId = initDocMap(docId);
            if (newId == -1)
            {
                continue;
            }

            maxNewDocID = Math.Max(newId, maxNewDocID);
            if (!(newIdToOldOrdinal.ContainsKey(newId) == false))
                throw new InvalidOperationException("newIdToOldOrdinal.ContainsKey(newId)==false");
            newIdToOldOrdinal.Put(newId, initializerIterator.Index());
        }

        if (maxNewDocID == -1)
        {
            return new int[0];
        }

        int[] oldToNewOrdinalMap = new int[initGraphSize];
        DummyArrays.Fill(oldToNewOrdinalMap, -1);
        KnnVectorValues.DocIndexIterator mergedVectorIterator = mergedVectorValues.GetEnumerator();
        for (int newDocId = mergedVectorIterator.NextDoc(); newDocId <= maxNewDocID; newDocId = mergedVectorIterator.NextDoc())
        {
            int oldOrd = newIdToOldOrdinal.GetOrDefault(newDocId, -1);
            if (oldOrd != -1)
            {
                int newOrd = mergedVectorIterator.Index();
                initializedNodes.Set(newOrd);
                oldToNewOrdinalMap[oldOrd] = newOrd;
            }
        }

        return oldToNewOrdinalMap;
    }
}
