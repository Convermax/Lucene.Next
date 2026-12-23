using static Lucene.Search.DocIdSetIterator;
using Lucene.Search;
using Lucene.Search.Knn;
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
public class HnswGraphSearcher : AbstractHnswGraphSearcher
{
    /// <summary>
    /// Scratch data structures that are used in each {@link #searchLevel} call. These can be expensive
    /// to allocate, so they're cleared and reused across calls.
    /// </summary>
    protected readonly NeighborQueue candidates;
    protected Lucene.Util.BitSet visited;
    protected int[] bulkNodes = null;
    protected float[] bulkScores = null;
    /// <summary>
    /// HNSW search is roughly logarithmic. This doesn't take maxConn into account, but it is a pretty
    /// good approximation.
    /// </summary>
    /// <param name = "k">neighbors to find</param>
    /// <param name = "graphSize">size of the graph</param>
    /// <returns>expected number of visited nodes</returns>
    public static int ExpectedVisitedNodes(int k, int graphSize)
    {
        return (int)((Math.Log(graphSize) * k));
    }

    /// <summary>
    /// Follows similar logic to {@link FixedBitSet#of(DocIdSetIterator, int)} to determine the best
    /// bit set given the expected number of visited nodes vs total graph size.
    /// </summary>
    /// <param name = "k">neighbors to find</param>
    /// <param name = "graphSize">size of the graph</param>
    /// <returns>a bit set appropriate for the expected number of visited nodes</returns>
    internal static Lucene.Util.BitSet CreateBitSet(int k, int graphSize)
    {
        return ExpectedVisitedNodes(k, graphSize) < (graphSize >>> 7) ? new SparseFixedBitSet(graphSize) : new FixedBitSet(graphSize);
    }

    /// <summary>
    /// Creates a new graph searcher.
    /// </summary>
    /// <param name = "candidates">max heap that will track the candidate nodes to explore</param>
    /// <param name = "visited">bit set that will track nodes that have already been visited</param>
    public HnswGraphSearcher(NeighborQueue candidates, Lucene.Util.BitSet visited)
    {
        this.candidates = candidates;
        this.visited = visited;
    }

    /// <summary>
    /// See {@link HnswGraphSearcher#search(RandomVectorScorer, KnnCollector, HnswGraph, Bits, int)}
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "knnCollector">a hnsw knn collector of top knn results to be returned</param>
    /// <param name = "graph">the graph values. May represent the entire graph, or a level in a hierarchical
    ///     graph.</param>
    /// <param name = "acceptOrds">{@link Bits} that represents the allowed document ordinals to match, or
    ///     {@code null} if they are all allowed to match.</param>
    public static void Search(RandomVectorScorer scorer, KnnCollector knnCollector, HnswGraph graph, Bits acceptOrds)
    {
        int filteredDocCount = 0;
        if (acceptOrds is Lucene.Util.BitSet bitSet)
        {
            // Use approximate cardinality as this is good enough, but ensure we don't exceed the graph
            // size as that is illogical
            filteredDocCount = Math.Min(bitSet.ApproximateCardinality(), graph.Size());
        }

        Search(scorer, knnCollector, graph, acceptOrds, filteredDocCount);
    }

    /// <summary>
    /// Searches the HNSW graph for the nearest neighbors of a query vector. If entry points are
    /// directly provided via the knnCollector, then the search will be initialized at those points.
    /// Otherwise, the search will discover the best entry point per the normal HNSW search algorithm.
    /// </summary>
    /// <param name = "scorer">the scorer to compare the query with the nodes</param>
    /// <param name = "knnCollector">a hnsw knn collector of top knn results to be returned</param>
    /// <param name = "graph">the graph values. May represent the entire graph, or a level in a hierarchical
    ///     graph.</param>
    /// <param name = "acceptOrds">{@link Bits} that represents the allowed document ordinals to match, or
    ///     {@code null} if they are all allowed to match.</param>
    /// <param name = "filteredDocCount">the number of docs that pass the filter</param>
    public static void Search(RandomVectorScorer scorer, KnnCollector knnCollector, HnswGraph graph, Bits acceptOrds, int filteredDocCount)
    {
        if (Asserts.Enabled && !(filteredDocCount >= 0 && filteredDocCount <= graph.Size()))
            throw new InvalidOperationException("filteredDocCount>=0&&filteredDocCount<=graph.Count");
        KnnSearchStrategy.Hnsw hnswStrategy;
        if (knnCollector.GetSearchStrategy()is KnnSearchStrategy.Hnsw hnsw)
        {
            hnswStrategy = hnsw;
        }
        else if (knnCollector.GetSearchStrategy()is KnnSearchStrategy.Seeded seededStr && seededStr.OriginalStrategy()is KnnSearchStrategy.Hnsw seedhnsw)
        {
            hnswStrategy = seedhnsw;
        }
        else
        {
            hnswStrategy = KnnSearchStrategy.Hnsw.DEFAULT;
        }

        AbstractHnswGraphSearcher innerSearcher;
        // First, check if we should use a filtered searcher
        if (acceptOrds != null && graph.MaxConn() != HnswGraph.UNKNOWN_MAX_CONN && filteredDocCount > 0 && hnswStrategy.UseFilteredSearch((float)(filteredDocCount) / graph.Size()))
        {
            innerSearcher = FilteredHnswGraphSearcher.Create(knnCollector.K(), graph, filteredDocCount, acceptOrds);
        }
        else
        {
            innerSearcher = new HnswGraphSearcher(new NeighborQueue(knnCollector.K(), true), CreateBitSet(knnCollector.K(), GetGraphSize(graph)));
        }

        // Then, check if we the search strategy is seeded
        AbstractHnswGraphSearcher graphSearcher;
        if (knnCollector.GetSearchStrategy()is KnnSearchStrategy.Seeded seeded && seeded.NumberOfEntryPoints() > 0)
        {
            graphSearcher = SeededHnswGraphSearcher.FromEntryPoints(innerSearcher, seeded.NumberOfEntryPoints(), seeded.EntryPoints(), graph.Size());
        }
        else
        {
            graphSearcher = innerSearcher;
        }

        graphSearcher.Search(knnCollector, scorer, graph, acceptOrds);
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
        KnnCollector knnCollector = new TopKnnCollector(topK, visitedLimit, null);
        OnHeapHnswGraphSearcher graphSearcher = new OnHeapHnswGraphSearcher(new NeighborQueue(topK, true), new SparseFixedBitSet(GetGraphSize(graph)));
        graphSearcher.Search(knnCollector, scorer, graph, acceptOrds);
        return knnCollector;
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
    internal override int[] FindBestEntryPoint(RandomVectorScorer scorer, HnswGraph graph, KnnCollector collector)
    {
        int currentEp = graph.EntryNode();
        if (currentEp == -1 || graph.NumLevels() == 1)
        {
            return new int[]
            {
                currentEp
            };
        }

        int size = GetGraphSize(graph);
        PrepareScratchState(size, graph.MaxConn() * 2);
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
                int numNodes = 0;
                while ((friendOrd = GraphNextNeighbor(graph)) != NO_MORE_DOCS)
                {
                    if (Asserts.Enabled && !(friendOrd < size))
                        throw new InvalidOperationException("friendOrd=" + friendOrd + "; size=" + size);
                    if (visited.GetAndSet(friendOrd))
                    {
                        continue;
                    }

                    if (collector.EarlyTerminated())
                    {
                        return new int[]
                        {
                            UNK_EP
                        };
                    }

                    bulkNodes[numNodes++] = friendOrd;
                }

                float maxScore = numNodes > 0 ? scorer.BulkScore(bulkNodes, bulkScores, numNodes) : float.NegativeInfinity;
                collector.IncVisitedCount(numNodes);
                if (maxScore > currentScore)
                {
                    for (int i = 0; i < numNodes; i++)
                    {
                        float score = bulkScores[i];
                        if (score > currentScore)
                        {
                            currentScore = score;
                            currentEp = bulkNodes[i];
                            foundBetter = true;
                        }
                    }
                }
            }
        }

        return collector.EarlyTerminated() ? new int[]
        {
            UNK_EP
        }

        : new int[]
        {
            currentEp
        };
    }

    /// <summary>
    /// Add the closest neighbors found to a priority queue (heap). These are returned in REVERSE
    /// proximity order -- the most distant neighbor of the topK found, i.e. the one with the lowest
    /// score/comparison value, will be at the top of the heap, while the closest neighbor will be the
    /// last to be popped.
    /// </summary>
    internal override void SearchLevel(KnnCollector results, RandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, Bits acceptOrds)
    {
        int size = GetGraphSize(graph);
        PrepareScratchState(size, graph.MaxConn() * 2);
        if (bulkScores == null || bulkScores.Length < eps.Length)
        {
            bulkScores = new float[eps.Length];
        }

        if (results.EarlyTerminated())
        {
            return;
        }

        ScoreEntryPoints(results, scorer, visited, eps, acceptOrds, candidates, bulkScores);
        if (results.EarlyTerminated())
        {
            return;
        }

        // A bound that holds the minimum similarity to the query vector that a candidate vector must
        // have to be considered.
        float minAcceptedSimilarity = MathUtils.NextUp(results.MinCompetitiveSimilarity());
        // We should allow exploring equivalent minAcceptedSimilarity values at least once
        bool shouldExploreMinSim = true;
        while (candidates.Size() > 0 && results.EarlyTerminated() == false)
        {
            // get the best candidate (closest or best scoring)
            float topCandidateSimilarity = candidates.TopScore();
            if (topCandidateSimilarity < minAcceptedSimilarity)
            {
                // if the similarity is equivalent to the minAcceptedSimilarity,
                // we should explore one candidate
                // however, running into many duplicates can be expensive,
                // so we should stop exploring if equivalent minimum scores are found
                if (shouldExploreMinSim && MathUtils.NextUp(topCandidateSimilarity) == minAcceptedSimilarity)
                {
                    shouldExploreMinSim = false;
                }
                else
                {
                    break;
                }
            }

            int topCandidateNode = candidates.Pop();
            GraphSeek(graph, level, topCandidateNode);
            int friendOrd;
            int numNodes = 0;
            while ((friendOrd = GraphNextNeighbor(graph)) != NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(friendOrd < size))
                    throw new InvalidOperationException("friendOrd=" + friendOrd + "; size=" + size);
                if (visited.GetAndSet(friendOrd))
                {
                    continue;
                }

                if (results.EarlyTerminated())
                {
                    break;
                }

                bulkNodes[numNodes++] = friendOrd;
            }

            numNodes = (int)(Math.Min(numNodes, results.VisitLimit() - results.VisitedCount()));
            results.IncVisitedCount(numNodes);
            if (numNodes > 0 && scorer.BulkScore(bulkNodes, bulkScores, numNodes) > results.MinCompetitiveSimilarity())
            {
                for (int i = 0; i < numNodes; i++)
                {
                    int node = bulkNodes[i];
                    float score = bulkScores[i];
                    if (score >= minAcceptedSimilarity)
                    {
                        candidates.Add(node, score);
                        if (acceptOrds == null || acceptOrds[node])
                        {
                            if (results.Collect(node, score))
                            {
                                float oldMinAcceptedSimilarity = minAcceptedSimilarity;
                                minAcceptedSimilarity = MathUtils.NextUp(results.MinCompetitiveSimilarity());
                                if (minAcceptedSimilarity > oldMinAcceptedSimilarity)
                                {
                                    // we adjusted our minAcceptedSimilarity, so we should explore the next equivalent
                                    // if necessary
                                    shouldExploreMinSim = true;
                                }
                            }
                        }
                    }
                }
            }

            if (results.GetSearchStrategy() != null)
            {
                results.GetSearchStrategy().NextVectorsBlock();
            }
        }
    }

    private void PrepareScratchState(int capacity, int bulkScoreSize)
    {
        candidates.Clear();
        if (visited.Length() < capacity)
        {
            visited = FixedBitSet.EnsureCapacityAndClear((FixedBitSet)(visited), capacity);
        }
        else
        {
            visited.Clear();
        }

        if (bulkNodes == null || bulkNodes.Length < bulkScoreSize)
        {
            bulkNodes = new int[bulkScoreSize];
            bulkScores = new float[bulkScoreSize];
        }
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

    internal static int GetGraphSize(HnswGraph graph)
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
        internal OnHeapHnswGraphSearcher(NeighborQueue candidates, Lucene.Util.BitSet visited) : base(candidates, visited)
        {
        }

        internal override void GraphSeek(HnswGraph graph, int level, int targetNode)
        {
            cur = ((OnHeapHnswGraph)(graph)).GetNeighbors(level, targetNode);
            upto = -1;
        }

        internal override int GraphNextNeighbor(HnswGraph graph)
        {
            if (++upto < cur.Size())
            {
                return cur.Nodes()[upto];
            }

            return NO_MORE_DOCS;
        }
    }
}
