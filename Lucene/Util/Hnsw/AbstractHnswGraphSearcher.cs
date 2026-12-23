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
public abstract class AbstractHnswGraphSearcher
{
    internal static readonly int UNK_EP = -1;
    /// <summary>
    /// Search a given level of the graph starting at the given entry points.
    /// </summary>
    /// <param name = "results">the collector to collect the results</param>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "level">the level of the graph to search</param>
    /// <param name = "eps">the entry points to start the search from</param>
    /// <param name = "graph">the HNSWGraph</param>
    /// <param name = "acceptOrds">the ordinals to accept for the results</param>
    internal abstract void SearchLevel(KnnCollector results, RandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, Bits acceptOrds);
    /// <summary>
    /// Function to find the best entry point from which to search the zeroth graph layer.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "graph">the HNSWGraph</param>
    /// <param name = "collector">the knn result collector</param>
    /// <returns>the best entry point, `-1` indicates graph entry node not set, or visitation limit
    ///     exceeded</returns>
    /// <exception cref = "IOException">When accessing the vectors or graph fails</exception>
    internal abstract int[] FindBestEntryPoint(RandomVectorScorer scorer, HnswGraph graph, KnnCollector collector);
    /// <summary>
    /// Search the graph for the given scorer. Gathering results in the provided collector that pass
    /// the provided acceptOrds.
    /// </summary>
    /// <param name = "results">the collector to collect the results</param>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "graph">the HNSWGraph</param>
    /// <param name = "acceptOrds">the ordinals to accept for the results</param>
    /// <exception cref = "IOException">When accessing the vectors or graph fails</exception>
    public virtual void Search(KnnCollector results, RandomVectorScorer scorer, HnswGraph graph, Bits acceptOrds)
    {
        int[] eps = FindBestEntryPoint(scorer, graph, results);
        if (Asserts.Enabled && !(eps != null && eps.Length > 0))
            throw new InvalidOperationException("eps!=null&&eps.length>0");
        if (eps[0] == UNK_EP)
        {
            return;
        }

        SearchLevel(results, scorer, 0, eps, graph, acceptOrds);
    }

    protected static void ScoreEntryPoints(KnnCollector results, RandomVectorScorer scorer, Lucene.Util.BitSet visited, int[] eps, Bits acceptOrds, NeighborQueue candidates, float[] scores)
    {
        if (Asserts.Enabled && !(eps != null && eps.Length > 0))
            throw new InvalidOperationException("eps!=null&&eps.length>0");
        if (Asserts.Enabled && !(scores != null && scores.Length >= eps.Length))
            throw new InvalidOperationException("scores!=null&&scores.length>=eps.length");
        scorer.BulkScore(eps, scores, eps.Length);
        results.IncVisitedCount(eps.Length);
        for (int i = 0; i < eps.Length; i++)
        {
            float score = scores[i];
            int ep = eps[i];
            visited.Set(ep);
            candidates.Add(ep, score);
            if (acceptOrds == null || acceptOrds[ep])
            {
                results.Collect(ep, score);
            }
        }
    }
}