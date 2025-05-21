using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Search.Knn;
public class TopKnnCollectorManager : KnnCollectorManager
{
    // the number of docs to collect
    private readonly int k;
    // the global score queue used to track the top scores collected across all leaves
    private readonly BlockingFloatHeap globalScoreQueue;
    public TopKnnCollectorManager(int k, IndexSearcher indexSearcher)
    {
        bool isMultiSegments = indexSearcher.GetIndexReader().Leaves().Count > 1;
        this.k = k;
        this.globalScoreQueue = isMultiSegments ? new BlockingFloatHeap(k) : null;
    }

    /// <summary>
    /// Return a new {@link TopKnnCollector} instance.
    /// </summary>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name = "context">the leaf reader context</param>
    public virtual KnnCollector NewCollector(int visitedLimit, LeafReaderContext context)
    {
        if (globalScoreQueue == null)
        {
            return new TopKnnCollector(k, visitedLimit);
        }
        else
        {
            return new MultiLeafKnnCollector(k, globalScoreQueue, new TopKnnCollector(k, visitedLimit));
        }
    }
}