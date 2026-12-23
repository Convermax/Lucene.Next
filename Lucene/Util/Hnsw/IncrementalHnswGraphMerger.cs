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
public class IncrementalHnswGraphMerger : HnswGraphMerger
{
    protected readonly FieldInfo fieldInfo;
    protected readonly RandomVectorScorerSupplier scorerSupplier;
    protected readonly int M;
    protected readonly int beamWidth;
    protected readonly IORunnable abortCheck;

    protected IList<GraphReader> graphReaders = new List<GraphReader>();
    protected internal GraphReader largestGraphReader;
    private int numReaders = 0;
    /// <summary>
    /// The maximum acceptable deletion percentage for a graph to be considered as the base graph.
    /// Graphs with deletion percentages above this threshold are not used for initialization as they
    /// may have degraded connectivity.
    /// 
    /// <p>A value of 40 means that if more than 40% of the graph's original vectors have been deleted,
    /// the graph will not be selected as the base.
    /// </summary>
    internal static readonly int DELETE_PCT_THRESHOLD = 40;
    /// <summary>
    /// Represents a vector reader that contains graph info.
    /// </summary>
    /// <param name = "reader">the vectors reader that provides the graph</param>
    /// <param name = "initDocMap">maps the reader's doc IDs to doc IDs in the merged segment</param>
    /// <param name = "graphSize">total number of nodes in the graph, including deleted ones</param>
    /// <param name = "liveVectorCount">number of nodes in the graph whose documents are live</param>
    protected internal record GraphReader(KnnVectorsReader reader, MergeState.DocMap initDocMap, int graphSize, int liveVectorCount)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public IncrementalHnswGraphMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth) : this(fieldInfo, scorerSupplier, M, beamWidth, null)
    {
    }

    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    /// <param name = "abortCheck">optional check invoked before every node insertion during graph construction;
    /// may throw {@link org.apache.lucene.index.MergePolicy.MergeAbortedException} to abort the
    /// build when the surrounding merge has been aborted, or null</param>
    public IncrementalHnswGraphMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, IORunnable abortCheck)
    {
        this.fieldInfo = fieldInfo;
        this.scorerSupplier = scorerSupplier;
        this.M = M;
        this.beamWidth = beamWidth;
        this.abortCheck = abortCheck;
    }

    /// <summary>
    /// Adds a reader to the graph merger if it meets the following criteria: 1. does not contain any
    /// deleted vector 2. is a HnswGraphProvider
    /// </summary>
    public virtual IncrementalHnswGraphMerger AddReader(KnnVectorsReader reader, MergeState.DocMap docMap, Bits liveDocs)
    {
        numReaders++;
        if (!(reader is HnswGraphProvider hgp))
        {
            return this;
        }

        HnswGraph graph = hgp.GetGraph(fieldInfo.name);
        if (graph == null || graph.Size() == 0)
        {
            return this;
        }

        KnnVectorValues knnVectorValues = fieldInfo.GetVectorEncoding() switch
        {
            VectorEncoding.BYTE => reader.GetByteVectorValues(fieldInfo.name),
            VectorEncoding.FLOAT16 => reader.GetFloat16VectorValues(fieldInfo.name),
            VectorEncoding.FLOAT32 => reader.GetFloatVectorValues(fieldInfo.name)};
        int candidateVectorCount = CountLiveVectors(liveDocs, knnVectorValues);
        int graphSize = graph.Size();
        GraphReader graphReader = new GraphReader(reader, docMap, graphSize, candidateVectorCount);
        int deletePct = ((graphSize - candidateVectorCount) * 100) / graphSize;
        if (deletePct <= DELETE_PCT_THRESHOLD && (largestGraphReader == null || candidateVectorCount > largestGraphReader.liveVectorCount))
        {
            largestGraphReader = graphReader;
        }

        // if graph has no deletes
        if (candidateVectorCount == graphSize)
        {
            graphReaders.Add(graphReader);
        }

        return this;
    }

    /// <summary>
    /// Builds a new HnswGraphBuilder
    /// </summary>
    /// <param name = "mergedVectorValues">vector values in the merged segment</param>
    /// <param name = "maxOrd">max num of vectors that will be merged into the graph</param>
    /// <returns>HnswGraphBuilder</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    protected virtual HnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        if (largestGraphReader == null)
        {
            return HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, HnswGraphBuilder.randSeed, maxOrd);
        }

        HnswGraph[] graphs = OrderGraphReaders();
        Lucene.Util.BitSet initializedNodes = graphReaders.Count == numReaders ? null : new FixedBitSet(maxOrd);
        int[][] ordMaps = GetNewOrdMapping(mergedVectorValues, initializedNodes);

        return MergingHnswGraphBuilder.FromGraphs(scorerSupplier, beamWidth, HnswGraphBuilder.randSeed, graphs, ordMaps, maxOrd, initializedNodes, abortCheck);
    }

    /// <summary>
    /// Orders {@link #graphReaders} so that {@link #largestGraphReader} comes first, adding it if it
    /// has deletions, and returns the graphs of the readers in that order. Must be called at most
    /// once, and only when {@link #largestGraphReader} is not null.
    /// </summary>
    /// <returns>the graphs to merge, starting with the graph to initialize the merged graph from</returns>
    /// <exception cref = "IOException">If an error occurs while reading a graph</exception>
    protected HnswGraph[] OrderGraphReaders()
    {
        if (!graphReaders.Contains(largestGraphReader))
        {
            graphReaders.Insert(0, largestGraphReader);
        }
        else
        {
            graphReaders.Sort(Comparator.ComparingInt< GraphReader>(v=>v.graphSize).Reversed());
        }

        HnswGraph[] graphs = new HnswGraph[graphReaders.Count];
        for (int i = 0; i < graphReaders.Count; i++)
        {
            HnswGraph graph = ((HnswGraphProvider)(graphReaders[i].reader)).GetGraph(fieldInfo.name);
            if (graph.Size() == 0)
            {
                throw new InvalidOperationException("Graph should not be empty");
            }

            graphs[i] = graph;
        }

        return graphs;
    }

    protected int[][] GetNewOrdMapping(KnnVectorValues mergedVectorValues, Lucene.Util.BitSet initializedNodes)
    {
        int numGraphs = graphReaders.Count;
        IntIntHashMap[] newDocIdToOldOrdinals = new IntIntHashMap[numGraphs];
        int[][] oldToNewOrdinalMap = new int[numGraphs][];
        for (int i = 0; i < numGraphs; i++)
        {
            KnnVectorValues.DocIndexIterator vectorsIter = null;
            switch (fieldInfo.GetVectorEncoding())
            {
                case VectorEncoding.BYTE:
                    vectorsIter = graphReaders[i].reader.GetByteVectorValues(fieldInfo.name).GetEnumerator();
                    break;
                case VectorEncoding.FLOAT16:
                    vectorsIter = graphReaders[i].reader.GetFloat16VectorValues(fieldInfo.name).GetEnumerator();
                    break;
                case VectorEncoding.FLOAT32:
                    vectorsIter = graphReaders[i].reader.GetFloatVectorValues(fieldInfo.name).GetEnumerator();
                    break;
            }

            newDocIdToOldOrdinals[i] = new IntIntHashMap(graphReaders[i].graphSize);
            MergeState.DocMap docMap = graphReaders[i].initDocMap;
            for (int docId = vectorsIter.NextDoc(); docId != NO_MORE_DOCS; docId = vectorsIter.NextDoc())
            {
                int newDocId = docMap(docId);
                newDocIdToOldOrdinals[i].Put(newDocId, vectorsIter.Index());
            }

            oldToNewOrdinalMap[i] = new int[graphReaders[i].graphSize];
            DummyArrays.Fill(oldToNewOrdinalMap[i], -1);
        }

        KnnVectorValues.DocIndexIterator mergedVectorIterator = mergedVectorValues.GetEnumerator();
        for (int docId = mergedVectorIterator.NextDoc(); docId < NO_MORE_DOCS; docId = mergedVectorIterator.NextDoc())
        {
            int newOrd = mergedVectorIterator.Index();
            for (int i = 0; i < numGraphs; i++)
            {
                int oldOrd = newDocIdToOldOrdinals[i].GetOrDefault(docId, -1);
                if (oldOrd != -1)
                {
                    oldToNewOrdinalMap[i][oldOrd] = newOrd;
                    if (initializedNodes != null)
                    {
                        initializedNodes.Set(newOrd);
                    }

                    break;
                }
            }
        }

        return oldToNewOrdinalMap;
    }

    public virtual OnHeapHnswGraph Merge(KnnVectorValues mergedVectorValues, InfoStream infoStream, int maxOrd)
    {
        HnswBuilder builder = CreateBuilder(mergedVectorValues, maxOrd);
        builder.SetInfoStream(infoStream);
        if (abortCheck != null)
        {
            builder.SetAbortCheck(abortCheck);
        }

        return builder.Build(maxOrd);
    }

    private static int CountLiveVectors(Bits liveDocs, KnnVectorValues knnVectorValues)
    {
        if (liveDocs == null)
        {
            return knnVectorValues.Size();
        }

        int count = 0;
        DocIdSetIterator docIdSetIterator = knnVectorValues.GetEnumerator();
        for (int doc = docIdSetIterator.NextDoc(); doc != NO_MORE_DOCS; doc = docIdSetIterator.NextDoc())
        {
            if (liveDocs[doc])
            {
                count++;
            }
        }

        return count;
    }

    Lucene.Util.Hnsw.HnswGraphMerger Lucene.Util.Hnsw.HnswGraphMerger.AddReader(Lucene.Codecs.KnnVectorsReader reader, Lucene.Index.MergeState.DocMap docMap, Lucene.Util.Bits liveDocs)
    {
        return AddReader(reader, docMap, liveDocs);
    }
}
