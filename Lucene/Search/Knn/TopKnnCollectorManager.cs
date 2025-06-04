using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Search.Knn;
public class TopKnnCollectorManager /*: KnnCollectorManager*/
{
    // the number of docs to collect
    private readonly int k;
    public TopKnnCollectorManager(int k, IndexSearcher indexSearcher)
    {
        this.k = k;
    }

    /// <summary>
    /// Return a new {@link TopKnnCollector} instance.
    /// </summary>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name = "context">the leaf reader context</param>
    public virtual KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
    {
        return new TopKnnCollector(k, visitedLimit, searchStrategy);
    }

    public virtual KnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        return new TopKnnCollector(k, visitedLimit, searchStrategy);
    }

    public virtual bool IsOptimistic()
    {
        return true;
    }
}