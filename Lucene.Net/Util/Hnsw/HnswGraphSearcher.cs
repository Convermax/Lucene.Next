using static Org.Apache.Lucene.Search.DocIdSetIterator;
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
public class HnswGraphSearcher
{
    /// <summary>
    /// Scratch data structures that are used in each {@link #searchLevel} call. These can be expensive
    /// to allocate, so they're cleared and reused across calls.
    /// </summary>
    private readonly NeighborQueue candidates;
    private Org.Apache.Lucene.Util.BitSet visited;
    /// <summary>
    /// Creates a new graph searcher.
    /// </summary>
    /// <param name = "candidates">max heap that will track the candidate nodes to explore</param>
    /// <param name = "visited">bit set that will track nodes that have already been visited</param>
    public HnswGraphSearcher(NeighborQueue candidates, Org.Apache.Lucene.Util.BitSet visited)
    {
        this.candidates = candidates;
        this.visited = visited;
    }

    /// <summary>
    /// Searches HNSW graph for the nearest neighbors of a query vector.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "knnCollector">a collector of top knn results to be returned</param>
    /// <param name = "graph">the graph values. May represent the entire graph, or a level in a hierarchical
    ///     graph.</param>
    /// <param name = "acceptOrds">{@link Bits} that represents the allowed document ordinals to match, or
    ///     {@code null} if they are all allowed to match.</param>
    public static void Search(RandomVectorScorer scorer, KnnCollector knnCollector, HnswGraph graph, Bits acceptOrds)
    {
        HnswGraphSearcher graphSearcher = new HnswGraphSearcher(new NeighborQueue(knnCollector.K(), true), new SparseFixedBitSet(GetGraphSize(graph)));
        Search(scorer, knnCollector, graph, graphSearcher, acceptOrds);
    }

    /// <summary>
    /// Search {@link OnHeapHnswGraph}, this method is thread safe.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "topK">the number of nodes to be returned</param>
    /// <param name = "graph">the graph values. May represent the entire graph, or a level in a hierarchical
    ///     graph.</param>
    /// <param name = "acceptOrds">{@link Bits} that represents the allowed document ordinals to match, or
    ///     {@code null} if they are all allowed to match.</param>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>a set of collected vectors holding the nearest neighbors found</returns>
    public static KnnCollector Search(RandomVectorScorer scorer, int topK, OnHeapHnswGraph graph, Bits acceptOrds, int visitedLimit)
    {
        KnnCollector knnCollector = new TopKnnCollector(topK, visitedLimit);
        OnHeapHnswGraphSearcher graphSearcher = new OnHeapHnswGraphSearcher(new NeighborQueue(topK, true), new SparseFixedBitSet(GetGraphSize(graph)));
        Search(scorer, knnCollector, graph, graphSearcher, acceptOrds);
        return knnCollector;
    }

    private static void Search(RandomVectorScorer scorer, KnnCollector knnCollector, HnswGraph graph, HnswGraphSearcher graphSearcher, Bits acceptOrds)
    {
        int ep = graphSearcher.FindBestEntryPoint(scorer, graph, knnCollector);
        if (ep != -1)
        {
            graphSearcher.SearchLevel(knnCollector, scorer, 0, new int[] { ep }, graph, acceptOrds);
        }
    }

    /// <summary>
    /// Searches for the nearest neighbors of a query vector in a given level.
    /// 
    /// <p>If the search stops early because it reaches the visited nodes limit, then the results will
    /// be marked incomplete through {@link NeighborQueue#incomplete()}.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "topK">the number of nearest to query results to return</param>
    /// <param name = "level">level to search</param>
    /// <param name = "eps">the entry points for search at this level expressed as level 0th ordinals</param>
    /// <param name = "graph">the graph values</param>
    /// <returns>a set of collected vectors holding the nearest neighbors found</returns>
    public virtual HnswGraphBuilder.GraphBuilderKnnCollector SearchLevel(RandomVectorScorer scorer, int topK, int level, int[] eps, HnswGraph graph)
    {
        HnswGraphBuilder.GraphBuilderKnnCollector results = new HnswGraphBuilder.GraphBuilderKnnCollector(topK);
        SearchLevel(results, scorer, level, eps, graph, null);
        return results;
    }

    /// <summary>
    /// Function to find the best entry point from which to search the zeroth graph layer.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "graph">the HNSWGraph</param>
    /// <param name = "collector">the knn result collector</param>
    /// <returns>the best entry point, `-1` indicates graph entry node not set, or visitation limit
    ///     exceeded</returns>
    /// <exception cref = "IOException">When accessing the vector fails</exception>
    private int FindBestEntryPoint(RandomVectorScorer scorer, HnswGraph graph, KnnCollector collector)
    {
        int currentEp = graph.EntryNode();
        if (currentEp == -1 || graph.NumLevels() == 1)
        {
            return currentEp;
        }

        int size = GetGraphSize(graph);
        PrepareScratchState(size);
        float currentScore = scorer.Score(currentEp);
        collector.IncVisitedCount(1);
        bool foundBetter;
        for (int level = graph.NumLevels() - 1; level >= 1; level--)
        {
            foundBetter = true;
            visited.Set(currentEp);
            // Keep searching the given level until we stop finding a better candidate entry point
            while (foundBetter)
            {
                foundBetter = false;
                GraphSeek(graph, level, currentEp);
                int friendOrd;
                while ((friendOrd = GraphNextNeighbor(graph)) != NO_MORE_DOCS)
                {
                    if (!(friendOrd < size))
                        Debug.Fail("friendOrd=" + friendOrd + "; size=" + size);
                    if (visited.GetAndSet(friendOrd))
                    {
                        continue;
                    }

                    if (collector.EarlyTerminated())
                    {
                        return -1;
                    }

                    float friendSimilarity = scorer.Score(friendOrd);
                    collector.IncVisitedCount(1);
                    if (friendSimilarity > currentScore)
                    {
                        currentScore = friendSimilarity;
                        currentEp = friendOrd;
                        foundBetter = true;
                    }
                }
            }
        }

        return collector.EarlyTerminated() ? -1 : currentEp;
    }

    /// <summary>
    /// Add the closest neighbors found to a priority queue (heap). These are returned in REVERSE
    /// proximity order -- the most distant neighbor of the topK found, i.e. the one with the lowest
    /// score/comparison value, will be at the top of the heap, while the closest neighbor will be the
    /// last to be popped.
    /// </summary>
    internal virtual void SearchLevel(KnnCollector results, RandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, Bits acceptOrds)
    {
        int size = GetGraphSize(graph);
        PrepareScratchState(size);
        foreach (int ep in eps)
        {
            if (visited.GetAndSet(ep) == false)
            {
                if (results.EarlyTerminated())
                {
                    break;
                }

                float score = scorer.Score(ep);
                results.IncVisitedCount(1);
                candidates.Add(ep, score);
                if (acceptOrds == null || acceptOrds[ep])
                {
                    results.Collect(ep, score);
                }
            }
        }

        // A bound that holds the minimum similarity to the query vector that a candidate vector must
        // have to be considered.
        float minAcceptedSimilarity = results.MinCompetitiveSimilarity();
        while (candidates.Count() > 0 && results.EarlyTerminated() == false)
        {
            // get the best candidate (closest or best scoring)
            float topCandidateSimilarity = candidates.TopScore();
            if (topCandidateSimilarity < minAcceptedSimilarity)
            {
                break;
            }

            int topCandidateNode = candidates.Pop();
            GraphSeek(graph, level, topCandidateNode);
            int friendOrd;
            while ((friendOrd = GraphNextNeighbor(graph)) != NO_MORE_DOCS)
            {
                if (!(friendOrd < size))
                    Debug.Fail("friendOrd=" + friendOrd + "; size=" + size);
                if (visited.GetAndSet(friendOrd))
                {
                    continue;
                }

                if (results.EarlyTerminated())
                {
                    break;
                }

                float friendSimilarity = scorer.Score(friendOrd);
                results.IncVisitedCount(1);
                if (friendSimilarity > minAcceptedSimilarity)
                {
                    candidates.Add(friendOrd, friendSimilarity);
                    if (acceptOrds == null || acceptOrds[friendOrd])
                    {
                        if (results.Collect(friendOrd, friendSimilarity))
                        {
                            minAcceptedSimilarity = results.MinCompetitiveSimilarity();
                        }
                    }
                }
            }
        }
    }

    private void PrepareScratchState(int capacity)
    {
        candidates.Clear();
        if (visited.length() < capacity)
        {
            visited = FixedBitSet.EnsureCapacity((FixedBitSet)(visited), capacity);
        }

        visited.Clear();
    }

    /// <summary>
    /// Seek a specific node in the given graph. The default implementation will just call {@link
    /// HnswGraph#seek(int, int)}
    /// </summary>
    /// <exception cref = "IOException">when seeking the graph</exception>
    internal virtual void GraphSeek(HnswGraph graph, int level, int targetNode)
    {
        graph.Seek(level, targetNode);
    }

    /// <summary>
    /// Get the next neighbor from the graph, you must call {@link #graphSeek(HnswGraph, int, int)}
    /// before calling this method. The default implementation will just call {@link
    /// HnswGraph#nextNeighbor()}
    /// </summary>
    /// <returns>see {@link HnswGraph#nextNeighbor()}</returns>
    /// <exception cref = "IOException">when advance neighbors</exception>
    internal virtual int GraphNextNeighbor(HnswGraph graph)
    {
        return graph.NextNeighbor();
    }

    private static int GetGraphSize(HnswGraph graph)
    {
        return graph.MaxNodeId() + 1;
    }

    /// <summary>
    /// This class allows {@link OnHeapHnswGraph} to be searched in a thread-safe manner by avoiding
    /// the unsafe methods (seek and nextNeighbor, which maintain state in the graph object) and
    /// instead maintaining the state in the searcher object.
    /// 
    /// <p>Note the class itself is NOT thread safe, but since each search will create a new Searcher,
    /// the search methods using this class are thread safe.
    /// </summary>
    private class OnHeapHnswGraphSearcher : HnswGraphSearcher
    {
        private NeighborArray cur;
        private int upto;
        private OnHeapHnswGraphSearcher(NeighborQueue candidates, Org.Apache.Lucene.Util.BitSet visited) : base(candidates, visited)
        {
        }

        internal override void GraphSeek(HnswGraph graph, int level, int targetNode)
        {
            cur = ((OnHeapHnswGraph)(graph)).GetNeighbors(level, targetNode);
            upto = -1;
        }

        internal override int GraphNextNeighbor(HnswGraph graph)
        {
            if (++upto < cur.Count())
            {
                return cur.Nodes()[upto];
            }

            return NO_MORE_DOCS;
        }
    }
}
