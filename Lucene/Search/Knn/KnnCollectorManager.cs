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
public interface KnnCollectorManager
{
    /// <summary>
    /// Return a new {@link KnnCollector} instance.
    /// </summary>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name = "searchStrategy">the optional search strategy configuration</param>
    /// <param name = "context">the leaf reader context</param>
    KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context);
    /// <summary>
    /// Return a new {@link KnnCollector} instance, generally with a specific k value, scaled per leaf
    /// statistics
    /// </summary>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name = "searchStrategy">the optional search strategy configuration</param>
    /// <param name = "context">the leaf reader context</param>
    /// <param name = "k">the number of neighbors to collect, this is the expected number of results</param>
    /// <returns>a new KnnCollector instance</returns>
    /// <exception cref = "IOException">if there is an error creating the collector</exception>
    KnnCollector NewOptimisticCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context, int k)
    {
        return null;
    }

    bool IsOptimistic()
    {
        return false;
    }

    static KnnCollectorManager Create(Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg)
    {
        return new AnonymousKnnCollectorManager(deleg);
    }

    class AnonymousKnnCollectorManager: KnnCollectorManager
    {
        private Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg;

        public AnonymousKnnCollectorManager(Func<int, KnnSearchStrategy, LeafReaderContext, KnnCollector> deleg)
        {
            this.deleg = deleg;
        }

        public KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
        {
            return deleg(visitedLimit, searchStrategy, context);
        }
    }
}