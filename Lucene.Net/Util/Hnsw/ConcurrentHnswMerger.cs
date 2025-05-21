using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public class ConcurrentHnswMerger : IncrementalHnswGraphMerger
{
    private readonly TaskExecutor taskExecutor;
    private readonly int numWorker;
    /// <summary>
    /// </summary>
    /// <param name = "fieldInfo">FieldInfo for the field being merged</param>
    public ConcurrentHnswMerger(FieldInfo fieldInfo, RandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, TaskExecutor taskExecutor, int numWorker) : base(fieldInfo, scorerSupplier, M, beamWidth)
    {
        this.taskExecutor = taskExecutor;
        this.numWorker = numWorker;
    }

    protected override HnswBuilder CreateBuilder(KnnVectorValues mergedVectorValues, int maxOrd)
    {
        if (initReader == null)
        {
            return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, M, beamWidth, new OnHeapHnswGraph(M, maxOrd), null);
        }

        HnswGraph initializerGraph = ((HnswGraphProvider)(initReader)).GetGraph(fieldInfo.name);
        Org.Apache.Lucene.Util.BitSet initializedNodes = new FixedBitSet(maxOrd);
        int[] oldToNewOrdinalMap = GetNewOrdMapping(mergedVectorValues, initializedNodes);
        return new HnswConcurrentMergeBuilder(taskExecutor, numWorker, scorerSupplier, M, beamWidth, InitializedHnswGraphBuilder.InitGraph(M, initializerGraph, oldToNewOrdinalMap, maxOrd), initializedNodes);
    }
}