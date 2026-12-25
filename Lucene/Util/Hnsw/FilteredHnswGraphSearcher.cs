using Lucene.Search;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Searches an HNSW graph to find nearest neighbors to a query vector. This particular
/// implementation is optimized for a filtered search, inspired by the <see href="https://arxiv.org/abs/2403.04871">ACORN-1 algorithm</see>. However, this implementation is
/// augmented in some ways, mainly:
///
/// <list type="bullet">
/// <item><description>It dynamically determines when the optimized filter step should occur based on some
///       filtered lambda. This is done per small world</description></item>
/// <item><description>The graph searcher doesn't always explore all the extended neighborhood and the number of
///       additional candidates is predicated on the original candidate's filtered percentage.</description></item>
/// </list>
/// </summary>
public class FilteredHnswGraphSearcher : HnswGraphSearcher
{
    // How many filtered candidates must be found to consider N-hop neighbors
    private static readonly float EXPANDED_EXPLORATION_LAMBDA = 0.10F;
    // How many extra neighbors to explore, used as a multiple to the candidates neighbor count
    private readonly int maxExplorationMultiplier;
    private readonly int minToScore;
    /// <summary>
    /// Creates a new graph searcher.
    /// </summary>
    private FilteredHnswGraphSearcher(NeighborQueue candidates, BitSet visited, int filterSize, HnswGraph graph) : base(candidates, visited)
    {
        if (Asserts.Enabled && !(graph.MaxConn() > 0))
            throw new InvalidOperationException("graph must have known max connections");
        float filterRatio = filterSize / (float)graph.Size();
        this.maxExplorationMultiplier = (int)MathUtils.Round(Math.Min(1 / filterRatio, graph.MaxConn() / 2.0));
        // As the filter gets exceptionally restrictive, we must spread out the exploration
        this.minToScore = (int)MathUtils.Round(Math.Min(Math.Max(0, 1.0 / filterRatio - (2.0 * graph.MaxConn())), graph.MaxConn()));
    }

    /// <summary>
    /// Creates a new filtered graph searcher.
    /// </summary>
    /// <param name = "k">the number of nearest neighbors to find</param>
    /// <param name = "graph">the graph to search</param>
    /// <param name = "filterSize">the number of vectors that pass the accepted ords filter</param>
    /// <param name = "acceptOrds">the accepted ords filter</param>
    /// <returns>a new graph searcher optimized for filtered search</returns>
    public static FilteredHnswGraphSearcher Create(int k, HnswGraph graph, int filterSize, IBits acceptOrds)
    {
        if (acceptOrds == null)
        {
            throw new ArgumentException("acceptOrds must not be null to used filtered search");
        }

        if (filterSize <= 0 || filterSize >= GetGraphSize(graph))
        {
            throw new ArgumentException("filterSize must be > 0 and < graph size");
        }

        return new FilteredHnswGraphSearcher(new NeighborQueue(k, true), BitSet(filterSize, GetGraphSize(graph), k), filterSize, graph);
    }

    private static BitSet BitSet(long filterSize, int graphSize, int topk)
    {
        float percentFiltered = (float)filterSize / graphSize;
        if (Asserts.Enabled && !(percentFiltered > 0.0F && percentFiltered < 1.0F))
            throw new InvalidOperationException("percentFiltered>0.0F&&percentFiltered<1.0F");
        double totalOps = Math.Log(graphSize) * topk;
        int approximateVisitation = (int)(totalOps / percentFiltered);
        return BitSet(approximateVisitation, graphSize);
    }

    private static BitSet BitSet(int expectedBits, int totalBits)
    {
        if (expectedBits < (totalBits >>> 7))
        {
            return new SparseFixedBitSet(totalBits);
        }
        else
        {
            return new FixedBitSet(totalBits);
        }
    }

    internal override void SearchLevel(IKnnCollector results, IRandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, IBits acceptOrds)
    {
        if (Asserts.Enabled && !(level == 0))
            throw new InvalidOperationException("Filtered search only works on the base level");
        int size = GetGraphSize(graph);
        PrepareScratchState();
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

        // Collect the vectors to score and potentially add as candidates
        IntArrayQueue toScore = new IntArrayQueue(graph.MaxConn() * 2 * maxExplorationMultiplier);
        IntArrayQueue toExplore = new IntArrayQueue(graph.MaxConn() * 2 * maxExplorationMultiplier);
        // A bound that holds the minimum similarity to the query vector that a candidate vector must
        // have to be considered.
        float minAcceptedSimilarity = MathUtils.NextUp(results.MinCompetitiveSimilarity());
        // Allow one candidate equivalent to the current minimum, matching HnswGraphSearcher.
        bool shouldExploreMinSim = true;
        while (candidates.Size() > 0 && results.EarlyTerminated() == false)
        {
            // get the best candidate (closest or best scoring)
            float topCandidateSimilarity = candidates.TopScore();
            if (topCandidateSimilarity < minAcceptedSimilarity)
            {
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
            graph.Seek(level, topCandidateNode);
            int neighborCount = graph.NeighborCount();
            toScore.Clear();
            toExplore.Clear();
            int friendOrd;
            while ((friendOrd = graph.NextNeighbor()) != NO_MORE_DOCS && toScore.IsFull() == false)
            {
                if (Asserts.Enabled && !(friendOrd < size))
                    throw new InvalidOperationException("friendOrd=" + friendOrd + "; size=" + size);
                if (visited.GetAndSet(friendOrd))
                {
                    continue;
                }

                if (acceptOrds[friendOrd])
                {
                    toScore.Add(friendOrd);
                }
                else
                {
                    toExplore.Add(friendOrd);
                }
            }

            // adjust to locally number of filtered candidates to explore
            float filteredAmount = toExplore.Count() / (float)neighborCount;
            int maxToScoreCount = (int)(neighborCount * Math.Min(maxExplorationMultiplier, 1F / (1F - filteredAmount)));
            int maxAdditionalToExploreCount = toExplore.Capacity() - 1;
            // There is enough filtered, or we don't have enough candidates to score and explore
            int totalExplored = toScore.Count() + toExplore.Count();
            if (toScore.Count() < maxToScoreCount && filteredAmount > EXPANDED_EXPLORATION_LAMBDA)
            {
                // Now we need to explore the neighbors of the neighbors
                int exploreFriend;
                while ((exploreFriend = toExplore.Poll()) != NO_MORE_DOCS && totalExplored < maxAdditionalToExploreCount && toScore.Count() < maxToScoreCount)
                {
                    GraphSeek(graph, level, exploreFriend);
                    int friendOfAFriendOrd;
                    while ((friendOfAFriendOrd = graph.NextNeighbor()) != NO_MORE_DOCS && toScore.Count() < maxToScoreCount)
                    {
                        if (visited.GetAndSet(friendOfAFriendOrd))
                        {
                            continue;
                        }

                        totalExplored++;
                        if (acceptOrds[friendOfAFriendOrd])
                        {
                            toScore.Add(friendOfAFriendOrd); // If we have YET to find a minimum of number candidates, we will continue to explore
                                                             // until our max
                        }
                        else if (totalExplored < maxAdditionalToExploreCount && toScore.Count() < minToScore)
                        {
                            toExplore.Add(friendOfAFriendOrd);
                        }
                    }
                }
            }

            // Ahead of Java: #16882. Score the vectors and add them to the candidate list, without exceeding the
            // visit limit

            if (Asserts.Enabled && !(toScore.upto == 0))
                throw new InvalidOperationException("toScore.upto==0");
            int numToScore = (int)Math.Min(toScore.Count(), results.VisitLimit() - results.VisitedCount());
            if (bulkScores == null || bulkScores.Length < numToScore)
            {
                bulkScores = new float[numToScore];
            }

            float maxScore = numToScore > 0 ? scorer.BulkScore(toScore.nodes, bulkScores, numToScore) : float.NegativeInfinity;
            results.IncVisitedCount(Math.Max(numToScore, 0));
            if (maxScore > results.MinCompetitiveSimilarity())
            {
                for (int i = 0; i < numToScore; i++)
                {
                    float friendSimilarity = bulkScores[i];
                    if (friendSimilarity >= minAcceptedSimilarity)
                    {
                        int ord = toScore.nodes[i];
                        candidates.Add(ord, friendSimilarity);
                        if (results.Collect(ord, friendSimilarity))
                        {
                            float oldMinAcceptedSimilarity = minAcceptedSimilarity;
                            minAcceptedSimilarity = MathUtils.NextUp(results.MinCompetitiveSimilarity());
                            if (minAcceptedSimilarity > oldMinAcceptedSimilarity)
                            {
                                shouldExploreMinSim = true;
                            }
                        }
                    }
                }
            }

            // all scored
            toScore.upto = toScore.size;
            if (results.GetSearchStrategy() != null)
            {
                results.GetSearchStrategy().NextVectorsBlock();
            }
        }
    }

    private void PrepareScratchState()
    {
        candidates.Clear();
        visited.Clear();
    }

    private class IntArrayQueue
    {
        internal readonly int[] nodes;
        internal int upto;
        internal int size;
        internal IntArrayQueue(int capacity)
        {
            nodes = new int[capacity];
        }

        internal virtual int Capacity()
        {
            return nodes.Length;
        }

        internal virtual int Count()
        {
            return size - upto;
        }

        internal virtual void Add(int node)
        {
            if (IsFull())
            {
                throw new NotSupportedException("Initial capacity should remain unchanged");
            }

            nodes[size++] = node;
        }

        internal virtual bool IsFull()
        {
            return size == nodes.Length;
        }

        internal virtual int Poll()
        {
            if (upto == size)
            {
                return NO_MORE_DOCS;
            }

            return nodes[upto++];
        }

        internal virtual void Clear()
        {
            upto = 0;
            size = 0;
        }
    }
}
